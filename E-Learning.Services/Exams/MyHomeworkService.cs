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
    // After handing in, the quiz (E7): failing it locks the next lesson's homework until the student passes.
    // A teacher may give one student a new deadline (E14). An ended subscription blocks homework (D3.1).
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
                    t.GroupId,
                    t.Homework.Title,
                    t.LessonDate,
                    t.OpensAt,
                    t.ClosesAt,
                    t.Homework.QuizQuestionCount,
                    t.Homework.QuizPassPercent,
                    t.Homework.QuizMaxAttempts,
                    QuestionCount = t.Homework.Questions.Count,
                    MaxScore = t.Homework.Questions.Sum(q => q.Points),
                    ExtendedUntil = _database.HomeworkExtensions.Where(e => e.TargetId == t.Id && e.StudentId == student.Id).Select(e => (DateTime?)e.ClosesAt).FirstOrDefault(),
                    Submission = t.Submissions.Where(s => s.StudentId == student.Id)
                        .Select(s => new
                        {
                            s.Status,
                            s.Score,
                            Answered = s.Answers.Count(a => a.ChoiceNumber != null || a.TrueFalse != null || a.Text != null || a.PhotoId != null),
                            Attempts = s.QuizAttempts.Select(a => new { a.FinishedAt, a.Passed, a.Score, a.MaxScore }).ToList(),
                        })
                        .FirstOrDefault(),
                })
                .ToListAsync();

            var now = UtcNow();
            var items = targets.Select(t => new
            {
                Source = t,
                Quiz = t.QuizQuestionCount == 0 ? null : QuizStatus(t.QuizQuestionCount, t.QuizPassPercent, t.QuizMaxAttempts, t.Submission?.Status,
                    t.Submission?.Attempts.Select(a => new AttemptInfo(a.FinishedAt != null, a.Passed, a.Score, a.MaxScore)).ToList() ?? []),
            }).ToList();

            return items.Select(item =>
            {
                var t = item.Source;
                // Locked by the quiz of the group's previous homework (the next older one in this list).
                var previous = items.Where(x => x.Source.GroupId == t.GroupId && x.Source.LessonDate < t.LessonDate).OrderByDescending(x => x.Source.LessonDate).FirstOrDefault();
                var locked = t.GroupId == student.GroupId && previous is not null && BlocksNext(previous.Quiz, previous.Source.Submission?.Status)
                    ? new LockDto { TargetId = previous.Source.Id, Title = previous.Source.Title }
                    : null;

                return new MyHomeworkItemDto
                {
                    TargetId = t.Id,
                    Title = t.Title,
                    LessonDate = t.LessonDate,
                    OpensAt = t.OpensAt,
                    ClosesAt = t.ExtendedUntil ?? t.ClosesAt,
                    State = HomeworkRules.StateOf(now, t.OpensAt, t.ExtendedUntil ?? t.ClosesAt, t.Submission?.Status),
                    QuestionCount = t.QuestionCount,
                    Answered = t.Submission?.Answered ?? 0,
                    Score = t.Submission?.Status == SubmissionStatus.Approved ? t.Submission.Score : null,
                    MaxScore = t.MaxScore,
                    Quiz = item.Quiz,
                    LockedBy = locked,
                };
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
            var openError = await CheckOpenAsync(target, student);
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
                target = (await FindTargetAsync(targetId, student))!;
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
            var openError = await CheckOpenAsync(target, student);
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

        // ---------- The quiz after the homework (E7) ----------

        public async Task<Result<QuizDto>> StartQuizAsync(int targetId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var student = me.Value;

            var target = await FindTargetAsync(targetId, student);
            if (target is null)
                return ExamErrors.NotForYou;
            var homework = target.Homework;
            if (homework.QuizQuestionCount == 0)
                return ExamErrors.NoQuiz;

            var submission = await _database.HomeworkSubmissions
                .Include(s => s.QuizAttempts).ThenInclude(a => a.Questions)
                .FirstOrDefaultAsync(s => s.TargetId == target.Id && s.StudentId == student.Id);
            if (submission is null || submission.Status == SubmissionStatus.InProgress)
                return ExamErrors.QuizAfterHandIn;
            if (submission.QuizAttempts.Any(a => a.Passed))
                return ExamErrors.QuizAlreadyPassed;

            // A try that was started and not finished continues with the same questions:
            // leaving and coming back must not give "easier" questions.
            var open = submission.QuizAttempts.FirstOrDefault(a => a.FinishedAt is null);
            if (open is not null)
                return await QuizOfAsync(open, homework, target.Id);

            if (submission.QuizAttempts.Count >= homework.QuizMaxAttempts)
                return ExamErrors.QuizNoTriesLeft;

            var homeworkQuestionIds = await _database.HomeworkQuestions.Where(q => q.HomeworkId == homework.Id).Select(q => q.QuestionId).ToListAsync();
            var chapterIds = await _database.Questions.Where(q => homeworkQuestionIds.Contains(q.Id)).Select(q => q.ChapterId).Distinct().ToListAsync();
            var candidates = await _database.Questions
                .Where(q => chapterIds.Contains(q.ChapterId) && !q.IsArchived && !homeworkQuestionIds.Contains(q.Id)
                            && (q.Type == QuestionType.MultipleChoice || q.Type == QuestionType.TrueFalse))
                .Select(q => q.Id)
                .ToListAsync();
            var usedBefore = submission.QuizAttempts.SelectMany(a => a.Questions).Select(q => q.QuestionId).ToHashSet();
            var picked = HomeworkRules.PickQuiz(candidates, homework.QuizQuestionCount, usedBefore, Random.Shared);
            if (picked.Count == 0)
                return ExamErrors.QuizNotEnoughQuestions(0);

            var attempt = new QuizAttempt
            {
                SubmissionId = submission.Id,
                AttemptNumber = submission.QuizAttempts.Count + 1,
                StartedAt = UtcNow(),
                MaxScore = picked.Count,
            };
            var order = 1;
            foreach (var id in picked)
                attempt.Questions.Add(new QuizAttemptQuestion { QuestionId = id, SortOrder = order++ });
            _database.QuizAttempts.Add(attempt);

            if (!await TrySaveAsync())
            {
                // Started twice at the same moment (two tabs): continue the one that was saved.
                var saved = await _database.QuizAttempts.Include(a => a.Questions).FirstAsync(a => a.SubmissionId == submission.Id && a.FinishedAt == null);
                return await QuizOfAsync(saved, homework, target.Id);
            }
            return await QuizOfAsync(attempt, homework, target.Id);
        }

        public async Task<Result<QuizResultDto>> FinishQuizAsync(int targetId, int attemptId, FinishQuizRequest request)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var student = me.Value;

            var target = await FindTargetAsync(targetId, student);
            if (target is null)
                return ExamErrors.NotForYou;

            var attempt = await _database.QuizAttempts
                .Include(a => a.Questions).ThenInclude(q => q.Question).ThenInclude(q => q.Choices)
                .Include(a => a.Submission)
                .FirstOrDefaultAsync(a => a.Id == attemptId && a.Submission.TargetId == target.Id && a.Submission.StudentId == student.Id);
            if (attempt is null)
                return ExamErrors.QuizAttemptNotFound;
            if (attempt.FinishedAt is not null)
                return ExamErrors.QuizAttemptFinished;

            foreach (var item in attempt.Questions)
            {
                var given = request.Answers.FirstOrDefault(a => a.QuestionId == item.QuestionId);
                item.ChoiceNumber = item.Question.Type == QuestionType.MultipleChoice ? given?.ChoiceNumber : null;
                item.TrueFalse = item.Question.Type == QuestionType.TrueFalse ? given?.TrueFalse : null;
                var answer = new HomeworkAnswer { ChoiceNumber = item.ChoiceNumber, TrueFalse = item.TrueFalse };
                item.IsCorrect = HomeworkRules.AutoGrade(item.Question, 1, answer) == 1;
            }
            attempt.Score = attempt.Questions.Count(q => q.IsCorrect);
            attempt.MaxScore = attempt.Questions.Count;
            attempt.Passed = HomeworkRules.QuizPassed(attempt.Score, attempt.MaxScore, target.Homework.QuizPassPercent);
            attempt.FinishedAt = UtcNow();
            await _database.SaveChangesAsync();

            var used = await _database.QuizAttempts.CountAsync(a => a.SubmissionId == attempt.SubmissionId);
            return new QuizResultDto
            {
                AttemptNumber = attempt.AttemptNumber,
                Score = attempt.Score,
                MaxScore = attempt.MaxScore,
                Passed = attempt.Passed,
                AttemptsLeft = attempt.Passed ? 0 : Math.Max(0, target.Homework.QuizMaxAttempts - used),
                Questions = attempt.Questions.OrderBy(q => q.SortOrder).Select(q =>
                {
                    var choices = q.Question.Choices.OrderBy(c => c.SortOrder).ToList();
                    return new QuizQuestionDto
                    {
                        QuestionId = q.QuestionId,
                        Type = (QuestionKind)q.Question.Type,
                        Text = q.Question.Text,
                        ImageId = q.Question.ImageId,
                        Choices = choices.Select(c => c.Text).ToList(),
                        ChoiceNumber = q.ChoiceNumber,
                        TrueFalse = q.TrueFalse,
                        CorrectChoiceNumber = q.Question.Type == QuestionType.MultipleChoice ? choices.FindIndex(c => c.IsCorrect) + 1 : null,
                        CorrectAnswer = q.Question.Type == QuestionType.TrueFalse ? q.Question.CorrectAnswer : null,
                        IsCorrect = q.IsCorrect,
                    };
                }).ToList(),
            };
        }

        private async Task<QuizDto> QuizOfAsync(QuizAttempt attempt, Homework homework, int targetId)
        {
            var ids = attempt.Questions.OrderBy(q => q.SortOrder).Select(q => q.QuestionId).ToList();
            var questions = await _database.Questions.AsNoTracking()
                .Where(q => ids.Contains(q.Id))
                .Select(q => new
                {
                    q.Id,
                    q.Type,
                    q.Text,
                    q.ImageId,
                    Choices = q.Choices.OrderBy(c => c.SortOrder).Select(c => c.Text).ToList(),
                })
                .ToListAsync();

            return new QuizDto
            {
                AttemptId = attempt.Id,
                AttemptNumber = attempt.AttemptNumber,
                MaxAttempts = homework.QuizMaxAttempts,
                PassPercent = homework.QuizPassPercent,
                // Never the right answers here: they come back only with the result.
                Questions = ids.Select(id => questions.Single(q => q.Id == id)).Select(q => new QuizQuestionDto
                {
                    QuestionId = q.Id,
                    Type = (QuestionKind)q.Type,
                    Text = q.Text,
                    ImageId = q.ImageId,
                    Choices = q.Choices,
                }).ToList(),
            };
        }

        // ---------- Photos and pictures ----------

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

        // A question picture, only when it belongs to a homework (or a quiz try of it) this student can open.
        public async Task<Result<QuestionImageFile>> GetQuestionImageAsync(int targetId, int imageId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var target = await FindTargetAsync(targetId, me.Value);
            if (target is null || UtcNow() < target.OpensAt)
                return ExamErrors.ImageNotFound;

            var studentId = me.Value.Id;
            var belongs = await _database.HomeworkQuestions.AnyAsync(q => q.HomeworkId == target.HomeworkId && q.Question.ImageId == imageId)
                          || await _database.QuizAttemptQuestions.AnyAsync(q => q.Attempt.Submission.TargetId == target.Id
                                                                                && q.Attempt.Submission.StudentId == studentId
                                                                                && q.Question.ImageId == imageId);
            if (!belongs)
                return ExamErrors.ImageNotFound;

            return await new QuestionBankService(_database).GetImageAsync(imageId);
        }

        // ---------- Helpers ----------

        private sealed record AttemptInfo(bool Finished, bool Passed, int Score, int MaxScore);

        private static QuizStatusDto QuizStatus(int questionCount, int passPercent, int maxAttempts, SubmissionStatus? submission, List<AttemptInfo> attempts)
        {
            var finished = attempts.Where(a => a.Finished).ToList();
            var passed = attempts.Any(a => a.Passed);
            var handedIn = submission is SubmissionStatus.Submitted or SubmissionStatus.Approved;
            var unfinished = attempts.Any(a => !a.Finished);
            return new QuizStatusDto
            {
                QuestionCount = questionCount,
                PassPercent = passPercent,
                MaxAttempts = maxAttempts,
                AttemptsUsed = attempts.Count,
                Passed = passed,
                BestPercent = finished.Count == 0 ? null : finished.Max(a => a.MaxScore == 0 ? 0 : a.Score * 100 / a.MaxScore),
                CanTry = handedIn && !passed && (unfinished || attempts.Count < maxAttempts),
            };
        }

        // The quiz of a handed-in homework blocks the next one until it is passed.
        // A homework that was never handed in does not block (it already counts as zero).
        private static bool BlocksNext(QuizStatusDto? quiz, SubmissionStatus? submission)
        {
            return quiz is not null && submission is SubmissionStatus.Submitted or SubmissionStatus.Approved && !quiz.Passed;
        }

        // The group's previous homework, when its quiz still blocks this one.
        private async Task<LockDto?> FindLockAsync(HomeworkTarget target, Student student)
        {
            if (target.GroupId != student.GroupId)
                return null;

            var previous = await _database.HomeworkTargets.AsNoTracking()
                .Where(t => t.GroupId == target.GroupId && t.LessonDate < target.LessonDate)
                .OrderByDescending(t => t.LessonDate)
                .Select(t => new
                {
                    t.Id,
                    t.Homework.Title,
                    t.Homework.QuizQuestionCount,
                    Submission = t.Submissions.Where(s => s.StudentId == student.Id)
                        .Select(s => new { s.Status, Passed = s.QuizAttempts.Any(a => a.Passed) })
                        .FirstOrDefault(),
                })
                .FirstOrDefaultAsync();
            if (previous is null || previous.QuizQuestionCount == 0 || previous.Submission is null)
                return null;
            if (previous.Submission.Status == SubmissionStatus.InProgress || previous.Submission.Passed)
                return null;
            return new LockDto { TargetId = previous.Id, Title = previous.Title };
        }

        private async Task<DateTime> ClosesAtForAsync(HomeworkTarget target, int studentId)
        {
            var extended = await _database.HomeworkExtensions.AsNoTracking()
                .Where(e => e.TargetId == target.Id && e.StudentId == studentId)
                .Select(e => (DateTime?)e.ClosesAt)
                .FirstOrDefaultAsync();
            return extended ?? target.ClosesAt;
        }

        private async Task<MyHomeworkDto> BuildAsync(HomeworkTarget target, Student student)
        {
            var submission = await _database.HomeworkSubmissions.AsNoTracking()
                .Include(s => s.QuizAttempts)
                .FirstOrDefaultAsync(s => s.TargetId == target.Id && s.StudentId == student.Id);
            var approved = submission?.Status == SubmissionStatus.Approved;
            var items = await HomeworkReview.LoadAsync(_database, target.HomeworkId, submission?.Id);
            var closesAt = await ClosesAtForAsync(target, student.Id);
            var state = HomeworkRules.StateOf(UtcNow(), target.OpensAt, closesAt, submission?.Status);
            var locked = await FindLockAsync(target, student);
            var homework = target.Homework;

            return new MyHomeworkDto
            {
                TargetId = target.Id,
                Title = homework.Title,
                ClosesAt = closesAt,
                State = state,
                CanAnswer = state == StudentHomeworkState.Open && locked is null,
                Score = approved ? submission!.Score : null,
                MaxScore = items.Sum(i => i.Points),
                LockedBy = state == StudentHomeworkState.Open ? locked : null,
                Quiz = homework.QuizQuestionCount == 0
                    ? null
                    : QuizStatus(homework.QuizQuestionCount, homework.QuizPassPercent, homework.QuizMaxAttempts, submission?.Status,
                        submission?.QuizAttempts.Select(a => new AttemptInfo(a.FinishedAt != null, a.Passed, a.Score, a.MaxScore)).ToList() ?? []),
                Questions = items.Select(i => new MyQuestionDto
                {
                    QuestionId = i.QuestionId,
                    AnswerId = i.AnswerId,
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

        private async Task<Error?> CheckOpenAsync(HomeworkTarget target, Student student)
        {
            var now = UtcNow();
            if (now < target.OpensAt)
                return ExamErrors.NotOpenYet;
            if (now >= await ClosesAtForAsync(target, student.Id))
                return ExamErrors.Closed;
            var locked = await FindLockAsync(target, student);
            if (locked is not null)
                return ExamErrors.LockedByQuiz(locked.Title);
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
