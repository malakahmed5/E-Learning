using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Students;
using ELearning.Services.Abstraction;
using ELearning.Services.Admin;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Exams;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Exams
{
    // Homework, student side. A student sees only the homework of the own group, answers while it is open,
    // hands it in once, and sees the grade and the right answers only after a person approves (E11).
    // An ended subscription blocks homework (decision D3.1).
    public class MyHomeworkService : IMyHomeworkService
    {
        public const int MaxPhotoBytes = 4 * 1024 * 1024;

        private readonly IELearningDbContext _database;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _clock;

        public MyHomeworkService(IELearningDbContext database, ICurrentUser currentUser, TimeProvider clock)
        {
            _database = database;
            _currentUser = currentUser;
            _clock = clock;
        }

        public async Task<Result<List<MyHomeworkItemDto>>> ListAsync()
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var student = me.Value;

            var targets = await _database.HomeworkTargets.AsNoTracking()
                .Where(t => t.GroupId == student.GroupId || t.Submissions.Any(s => s.StudentId == student.Id))
                .OrderByDescending(t => t.LessonDate)
                .Take(100)
                .Select(t => new
                {
                    t.Id,
                    t.Homework.Title,
                    t.LessonDate,
                    t.OpensAt,
                    t.ClosesAt,
                    QuestionCount = t.Homework.Questions.Count,
                    MaxScore = t.Homework.Questions.Sum(q => q.Points),
                    Submission = t.Submissions.Where(s => s.StudentId == student.Id)
                        .Select(s => new { s.Status, s.Score, Answered = s.Answers.Count(a => a.ChoiceNumber != null || a.TrueFalse != null || a.Text != null || a.PhotoId != null) })
                        .FirstOrDefault(),
                })
                .ToListAsync();

            var now = UtcNow();
            return targets.Select(t => new MyHomeworkItemDto
            {
                TargetId = t.Id,
                Title = t.Title,
                LessonDate = t.LessonDate,
                OpensAt = t.OpensAt,
                ClosesAt = t.ClosesAt,
                State = HomeworkRules.StateOf(now, t.OpensAt, t.ClosesAt, t.Submission?.Status),
                QuestionCount = t.QuestionCount,
                Answered = t.Submission?.Answered ?? 0,
                Score = t.Submission?.Status == SubmissionStatus.Approved ? t.Submission.Score : null,
                MaxScore = t.MaxScore,
            }).ToList();
        }

        public async Task<Result<MyHomeworkDto>> GetAsync(int targetId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];

            var target = await FindTargetAsync(targetId, me.Value);
            if (target is null)
                return ExamErrors.NotForYou;
            if (UtcNow() < target.OpensAt)
                return ExamErrors.NotOpenYet;

            return await BuildAsync(target, me.Value);
        }

        public async Task<Result<MyHomeworkDto>> SaveAnswerAsync(int targetId, int questionId, SaveAnswerRequest request)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var student = me.Value;

            var target = await FindTargetAsync(targetId, student);
            if (target is null)
                return ExamErrors.NotForYou;
            var openError = CheckOpen(target);
            if (openError is not null)
                return openError;

            var item = await _database.HomeworkQuestions
                .Include(q => q.Question).ThenInclude(q => q.Choices)
                .FirstOrDefaultAsync(q => q.HomeworkId == target.HomeworkId && q.QuestionId == questionId);
            if (item is null)
                return ExamErrors.QuestionNotInHomework;

            var fitError = await CheckFitsAsync(item.Question, request, student.Id);
            if (fitError is not null)
                return fitError;

            // Two answers saved at the same moment (a quick click right after typing) may both try to start
            // the hand-in, or write the same answer row; the unique indexes refuse the second one.
            // The refused one then tries once more, on top of what the first one saved, so no answer is lost.
            for (var attempt = 1; ; attempt++)
            {
                var submission = await GetOrStartSubmissionAsync(target, student);
                if (submission.Status != SubmissionStatus.InProgress)
                    return ExamErrors.AlreadySubmitted;

                var answer = submission.Answers.FirstOrDefault(a => a.QuestionId == questionId);
                if (answer is null)
                {
                    answer = new HomeworkAnswer { QuestionId = questionId };
                    submission.Answers.Add(answer);
                }
                answer.ChoiceNumber = request.ChoiceNumber;
                answer.TrueFalse = request.TrueFalse;
                answer.Text = string.IsNullOrWhiteSpace(request.Text) ? null : request.Text.Trim();
                answer.PhotoId = request.PhotoId;

                if (await TrySaveAsync())
                    return await BuildAsync(target, student);
                if (attempt == 2)
                    return ExamErrors.AlreadySubmitted;
            }
        }

        public async Task<Result<MyHomeworkDto>> SubmitAsync(int targetId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var student = me.Value;

            var target = await FindTargetAsync(targetId, student);
            if (target is null)
                return ExamErrors.NotForYou;
            var openError = CheckOpen(target);
            if (openError is not null)
                return openError;

            var submission = await GetOrStartSubmissionAsync(target, student);
            if (submission.Status != SubmissionStatus.InProgress)
                return ExamErrors.AlreadySubmitted;

            // Every question gets a row, so unanswered ones count as zero and nothing is left "waiting".
            var items = await _database.HomeworkQuestions
                .Include(q => q.Question).ThenInclude(q => q.Choices)
                .Where(q => q.HomeworkId == target.HomeworkId)
                .ToListAsync();
            foreach (var item in items)
            {
                var answer = submission.Answers.FirstOrDefault(a => a.QuestionId == item.QuestionId);
                if (answer is null)
                {
                    answer = new HomeworkAnswer { QuestionId = item.QuestionId };
                    submission.Answers.Add(answer);
                }
                answer.AwardedPoints = HomeworkRules.AutoGrade(item.Question, item.Points, answer);
                if (answer.AwardedPoints is not null)
                    answer.GradedAt = UtcNow();
            }

            submission.Status = SubmissionStatus.Submitted;
            submission.SubmittedAt = UtcNow();
            submission.MaxScore = items.Sum(i => i.Points);
            submission.Score = HomeworkRules.Total(submission.Answers.Select(a => a.AwardedPoints));

            if (!await TrySaveAsync())
                return ExamErrors.AlreadySubmitted;
            return await BuildAsync(target, student);
        }

        public async Task<Result<UploadedImageDto>> SavePhotoAsync(byte[] data)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];

            if (data.Length == 0 || data.Length > MaxPhotoBytes)
                return ExamErrors.PhotoTooLarge;
            var contentType = BrandingService.DetectImageType(data);
            if (contentType is null)
                return ExamErrors.ImageType;

            var photo = new AnswerPhoto { StudentId = me.Value.Id, ContentType = contentType, Data = data };
            _database.AnswerPhotos.Add(photo);
            await _database.SaveChangesAsync();
            return new UploadedImageDto { Id = photo.Id };
        }

        // Only the student's own photos.
        public async Task<Result<QuestionImageFile>> GetPhotoAsync(int photoId)
        {
            var student = await FindStudentAsync();
            if (student is null)
                return ExamErrors.NotAStudent;

            var photo = await _database.AnswerPhotos.AsNoTracking()
                .Where(p => p.Id == photoId && p.StudentId == student.Id)
                .Select(p => new QuestionImageFile { ContentType = p.ContentType, Data = p.Data })
                .FirstOrDefaultAsync();
            if (photo is null)
                return ExamErrors.ImageNotFound;
            return photo;
        }

        // A question picture, only when it belongs to a homework this student can open.
        public async Task<Result<QuestionImageFile>> GetQuestionImageAsync(int targetId, int imageId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var target = await FindTargetAsync(targetId, me.Value);
            if (target is null || UtcNow() < target.OpensAt)
                return ExamErrors.ImageNotFound;

            var belongs = await _database.HomeworkQuestions.AnyAsync(q => q.HomeworkId == target.HomeworkId && q.Question.ImageId == imageId);
            if (!belongs)
                return ExamErrors.ImageNotFound;

            return await new QuestionBankService(_database).GetImageAsync(imageId);
        }

        // ---------- Helpers ----------

        private async Task<MyHomeworkDto> BuildAsync(HomeworkTarget target, Student student)
        {
            var submission = await _database.HomeworkSubmissions.AsNoTracking()
                .FirstOrDefaultAsync(s => s.TargetId == target.Id && s.StudentId == student.Id);
            var approved = submission?.Status == SubmissionStatus.Approved;
            var items = await HomeworkReview.LoadAsync(_database, target.HomeworkId, submission?.Id);
            var state = HomeworkRules.StateOf(UtcNow(), target.OpensAt, target.ClosesAt, submission?.Status);

            return new MyHomeworkDto
            {
                TargetId = target.Id,
                Title = target.Homework.Title,
                ClosesAt = target.ClosesAt,
                State = state,
                CanAnswer = state == StudentHomeworkState.Open,
                Score = approved ? submission!.Score : null,
                MaxScore = items.Sum(i => i.Points),
                Questions = items.Select(i => new MyQuestionDto
                {
                    QuestionId = i.QuestionId,
                    Type = i.Type,
                    Text = i.Text,
                    ImageId = i.ImageId,
                    Points = i.Points,
                    Choices = i.Choices.Select(c => c.Text).ToList(),
                    ChoiceNumber = i.ChoiceNumber,
                    TrueFalse = i.TrueFalse,
                    AnswerText = i.AnswerText,
                    PhotoId = i.PhotoId,
                    // The right answers stay hidden until a person approves the hand-in.
                    CorrectChoiceNumber = approved && i.Type == QuestionKind.MultipleChoice ? i.Choices.FindIndex(c => c.IsCorrect) + 1 : null,
                    CorrectAnswer = approved ? i.CorrectAnswer : null,
                    ModelAnswer = approved ? i.ModelAnswer : null,
                    AwardedPoints = approved ? i.AwardedPoints : null,
                }).ToList(),
            };
        }

        private Error? CheckOpen(HomeworkTarget target)
        {
            var now = UtcNow();
            if (now < target.OpensAt)
                return ExamErrors.NotOpenYet;
            if (now >= target.ClosesAt)
                return ExamErrors.Closed;
            return null;
        }

        // The answer must match the question type, and a photo must be the student's own.
        private async Task<Error?> CheckFitsAsync(Question question, SaveAnswerRequest request, int studentId)
        {
            var fits = question.Type switch
            {
                QuestionType.MultipleChoice => request.TrueFalse is null && request.Text is null && request.PhotoId is null
                                               && (request.ChoiceNumber is null || request.ChoiceNumber <= question.Choices.Count),
                QuestionType.TrueFalse => request.ChoiceNumber is null && request.Text is null && request.PhotoId is null,
                QuestionType.Written => request.ChoiceNumber is null && request.TrueFalse is null && request.PhotoId is null,
                QuestionType.Photo => request.ChoiceNumber is null && request.TrueFalse is null,
                _ => false,
            };
            if (!fits)
                return ExamErrors.AnswerDoesNotFit;

            if (request.PhotoId is not null && !await _database.AnswerPhotos.AnyAsync(p => p.Id == request.PhotoId && p.StudentId == studentId))
                return ExamErrors.ImageNotFound;
            return null;
        }

        private async Task<HomeworkSubmission> GetOrStartSubmissionAsync(HomeworkTarget target, Student student)
        {
            var submission = await _database.HomeworkSubmissions
                .Include(s => s.Answers)
                .FirstOrDefaultAsync(s => s.TargetId == target.Id && s.StudentId == student.Id);
            if (submission is not null)
                return submission;

            submission = new HomeworkSubmission { TargetId = target.Id, StudentId = student.Id };
            _database.HomeworkSubmissions.Add(submission);
            return submission;
        }

        // The homework of the student's group; or one the student already handed in before moving to another group.
        private Task<HomeworkTarget?> FindTargetAsync(int targetId, Student student)
        {
            return _database.HomeworkTargets
                .Include(t => t.Homework)
                .FirstOrDefaultAsync(t => t.Id == targetId
                                          && (t.GroupId == student.GroupId || t.Submissions.Any(s => s.StudentId == student.Id)));
        }

        private Task<Student?> FindStudentAsync()
        {
            var userId = _currentUser.TenantUserId;
            return _database.Students.Include(s => s.User).FirstOrDefaultAsync(s => s.UserId == userId);
        }

        private async Task<Result<Student>> FindMeAsync()
        {
            var student = await FindStudentAsync();
            if (student is null)
                return ExamErrors.NotAStudent;
            if (student.AccessEndsAt is null || student.AccessEndsAt <= UtcNow())
                return ExamErrors.SubscriptionNeeded;
            return student;
        }

        private DateTime UtcNow()
        {
            return _clock.GetUtcNow().UtcDateTime;
        }

        private async Task<bool> TrySaveAsync()
        {
            try
            {
                await _database.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException)
            {
                // Two saves at the same moment (two tabs): the unique indexes keep one hand-in and one answer per question.
                _database.ChangeTracker.Clear();
                return false;
            }
        }
    }
}
