using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Services.Abstraction;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Exams;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Exams
{
    // Homework, staff side (decisions E6, E9, E11, E12): make it from the bank for a lesson of one or more groups,
    // see who handed it in, grade written and photo answers, and approve. Every change by an assistant is in the activity log.
    public class HomeworkService : IHomeworkService
    {
        private readonly IELearningDbContext _database;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _clock;

        public HomeworkService(IELearningDbContext database, ICurrentUser currentUser, TimeProvider clock)
        {
            _database = database;
            _currentUser = currentUser;
            _clock = clock;
        }

        public async Task<Result<HomeworkDetailDto>> CreateAsync(CreateHomeworkRequest request)
        {
            var groupIds = request.GroupIds.Distinct().ToList();
            var groups = await _database.Groups.Include(g => g.Schedules).Where(g => groupIds.Contains(g.Id)).ToListAsync();
            if (groups.Count != groupIds.Count)
                return ExamErrors.GroupNotFound;
            if (groups.Select(g => g.GradeLevel).Distinct().Count() != 1)
                return ExamErrors.GroupsOfOneYear;
            var grade = groups[0].GradeLevel;

            // Questions of the same year, in use, in the order the teacher picked them.
            var questionIds = request.QuestionIds.Distinct().ToList();
            var questions = await _database.Questions.Where(q => questionIds.Contains(q.Id) && !q.IsArchived && !q.IsAnswerSheet && q.GradeLevel == grade).ToListAsync();
            if (questions.Count != questionIds.Count)
                return ExamErrors.QuestionsNotUsable;

            // The quiz draws multiple choice and true/false questions of the same chapters, not the homework's own.
            if (request.QuizQuestionCount > 0)
            {
                var chapterIds = questions.Select(q => q.ChapterId).Distinct().ToList();
                var available = await _database.Questions.CountAsync(q => chapterIds.Contains(q.ChapterId) && !q.IsArchived
                    && (q.Type == QuestionType.MultipleChoice || q.Type == QuestionType.TrueFalse) && !questionIds.Contains(q.Id));
                if (available < request.QuizQuestionCount)
                    return ExamErrors.QuizNotEnoughQuestions(available);
            }

            var homework = new Homework
            {
                Title = request.Title.Trim(),
                GradeLevel = grade,
                CloseHoursBefore = request.CloseHoursBefore,
                QuizQuestionCount = request.QuizQuestionCount,
                QuizPassPercent = request.QuizPassPercent,
                QuizMaxAttempts = request.QuizMaxAttempts,
            };
            var order = 1;
            foreach (var id in questionIds)
                homework.Questions.Add(new HomeworkQuestion { QuestionId = id, SortOrder = order++, Points = questions.Single(q => q.Id == id).Points });

            foreach (var group in groups)
            {
                var lessons = group.Schedules.Select(s => new HomeworkSchedule.Lesson(s.DayOfWeek, s.StartTime, s.EndTime)).ToList();
                var window = HomeworkSchedule.For(request.LessonDate, lessons, request.CloseHoursBefore);
                if (window is null)
                    return ExamErrors.NotALessonDay(group.Name);
                if (await _database.HomeworkTargets.AnyAsync(t => t.GroupId == group.Id && t.LessonDate == request.LessonDate))
                    return ExamErrors.LessonHasHomework(group.Name);

                homework.Targets.Add(new HomeworkTarget
                {
                    GroupId = group.Id,
                    LessonDate = request.LessonDate,
                    OpensAt = window.OpensAtUtc,
                    ClosesAt = window.ClosesAtUtc,
                });
            }

            _database.Homeworks.Add(homework);
            try
            {
                await _database.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Someone gave the same lesson a homework at the same moment: the unique index refused this one.
                _database.ChangeTracker.Clear();
                return ExamErrors.LessonHasHomework(groups[0].Name);
            }
            return await GetAsync(homework.Id);
        }

        public async Task<List<HomeworkDto>> ListAsync(int? groupId)
        {
            var homeworks = _database.Homeworks.AsNoTracking();
            if (groupId is not null)
                homeworks = homeworks.Where(h => h.Targets.Any(t => t.GroupId == groupId));

            var list = await homeworks
                .OrderByDescending(h => h.Targets.Max(t => t.LessonDate)).ThenByDescending(h => h.Id)
                .Take(200)
                .Select(h => new HomeworkDto
                {
                    Id = h.Id,
                    Title = h.Title,
                    GradeLevel = (int)h.GradeLevel,
                    CloseHoursBefore = h.CloseHoursBefore,
                    QuestionCount = h.Questions.Count,
                    MaxScore = h.Questions.Sum(q => q.Points),
                    QuizQuestionCount = h.QuizQuestionCount,
                    QuizPassPercent = h.QuizPassPercent,
                    QuizMaxAttempts = h.QuizMaxAttempts,
                    CreatedAt = h.CreatedAt,
                    Targets = h.Targets.OrderBy(t => t.Group.Name).Select(t => new HomeworkTargetDto
                    {
                        TargetId = t.Id,
                        GroupId = t.GroupId,
                        GroupName = t.Group.Name,
                        LessonDate = t.LessonDate,
                        OpensAt = t.OpensAt,
                        ClosesAt = t.ClosesAt,
                        Students = t.Group.Students.Count(s => s.User.IsActive),
                        Submitted = t.Submissions.Count(s => s.Status != SubmissionStatus.InProgress),
                        Approved = t.Submissions.Count(s => s.Status == SubmissionStatus.Approved),
                        Waiting = t.Submissions.Count(s => s.Status == SubmissionStatus.Submitted),
                    }).ToList(),
                })
                .ToListAsync();
            return list;
        }

        public async Task<Result<HomeworkDetailDto>> GetAsync(int homeworkId)
        {
            var summary = (await ListForIdAsync(homeworkId)).FirstOrDefault();
            if (summary is null)
                return ExamErrors.HomeworkNotFound;

            var questions = await _database.HomeworkQuestions.AsNoTracking()
                .Where(q => q.HomeworkId == homeworkId)
                .OrderBy(q => q.SortOrder)
                .Select(q => new { q.QuestionId, q.Points })
                .ToListAsync();
            var bank = new QuestionBankService(_database);
            var detail = new HomeworkDetailDto
            {
                Id = summary.Id,
                Title = summary.Title,
                GradeLevel = summary.GradeLevel,
                CloseHoursBefore = summary.CloseHoursBefore,
                QuestionCount = summary.QuestionCount,
                MaxScore = summary.MaxScore,
                QuizQuestionCount = summary.QuizQuestionCount,
                QuizPassPercent = summary.QuizPassPercent,
                QuizMaxAttempts = summary.QuizMaxAttempts,
                CreatedAt = summary.CreatedAt,
                Targets = summary.Targets,
            };
            foreach (var question in questions)
            {
                var dto = await bank.GetAsync(question.QuestionId);
                detail.Questions.Add(new HomeworkQuestionDto { QuestionId = question.QuestionId, Points = question.Points, Question = dto.Value });
            }
            return detail;
        }

        public async Task<Result> DeleteAsync(int homeworkId)
        {
            var homework = await _database.Homeworks.FirstOrDefaultAsync(h => h.Id == homeworkId);
            if (homework is null)
                return ExamErrors.HomeworkNotFound;
            if (await _database.HomeworkSubmissions.AnyAsync(s => s.Target.HomeworkId == homeworkId))
                return ExamErrors.HasSubmissions;

            _database.Homeworks.Remove(homework);
            await _database.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<Result<TargetSubmissionsDto>> GetSubmissionsAsync(int targetId)
        {
            var target = await _database.HomeworkTargets.AsNoTracking()
                .Where(t => t.Id == targetId)
                .Select(t => new { t.Id, t.HomeworkId, t.Homework.Title, GroupName = t.Group.Name, t.GroupId, t.LessonDate, t.OpensAt, t.ClosesAt, MaxScore = t.Homework.Questions.Sum(q => q.Points) })
                .FirstOrDefaultAsync();
            if (target is null)
                return ExamErrors.HomeworkNotFound;

            var students = await _database.Students.AsNoTracking()
                .Where(s => s.GroupId == target.GroupId && s.User.IsActive)
                .OrderBy(s => s.User.FullName)
                .Select(s => new { s.Id, s.User.FullName })
                .ToListAsync();
            var submissions = await _database.HomeworkSubmissions.AsNoTracking()
                .Where(s => s.TargetId == targetId)
                .Select(s => new
                {
                    s.Id,
                    s.StudentId,
                    s.Status,
                    s.SubmittedAt,
                    s.Score,
                    Ungraded = s.Answers.Count(a => a.AwardedPoints == null),
                    StudentName = s.Student.User.FullName,
                    QuizAttempts = s.QuizAttempts.Count(a => a.FinishedAt != null),
                    QuizPassed = s.QuizAttempts.Any(a => a.Passed),
                })
                .ToListAsync();
            var extensions = await _database.HomeworkExtensions.AsNoTracking()
                .Where(e => e.TargetId == targetId)
                .ToDictionaryAsync(e => e.StudentId, e => e.ClosesAt);
            var hasQuiz = await _database.HomeworkTargets.Where(t => t.Id == targetId).Select(t => t.Homework.QuizQuestionCount > 0).FirstAsync();

            var now = UtcNow();
            var rows = students.Select(s =>
            {
                var submission = submissions.FirstOrDefault(x => x.StudentId == s.Id);
                var extended = extensions.TryGetValue(s.Id, out var until) ? until : (DateTime?)null;
                return new SubmissionRowDto
                {
                    StudentId = s.Id,
                    StudentName = s.FullName,
                    SubmissionId = submission?.Id,
                    State = HomeworkRules.StateOf(now, target.OpensAt, extended ?? target.ClosesAt, submission?.Status),
                    SubmittedAt = submission?.SubmittedAt,
                    Score = submission?.Score,
                    MaxScore = target.MaxScore,
                    Ungraded = submission?.Status == SubmissionStatus.Submitted ? submission.Ungraded : 0,
                    QuizPassed = hasQuiz && submission is not null && submission.QuizAttempts > 0 ? submission.QuizPassed : null,
                    QuizAttempts = submission?.QuizAttempts ?? 0,
                    ExtendedUntil = extended,
                };
            }).ToList();

            // A student who moved to another group after handing in still appears with the hand-in.
            foreach (var moved in submissions.Where(x => students.All(s => s.Id != x.StudentId)))
            {
                rows.Add(new SubmissionRowDto
                {
                    StudentId = moved.StudentId,
                    StudentName = moved.StudentName,
                    SubmissionId = moved.Id,
                    State = HomeworkRules.StateOf(now, target.OpensAt, target.ClosesAt, moved.Status),
                    SubmittedAt = moved.SubmittedAt,
                    Score = moved.Score,
                    MaxScore = target.MaxScore,
                    Ungraded = moved.Status == SubmissionStatus.Submitted ? moved.Ungraded : 0,
                });
            }

            return new TargetSubmissionsDto
            {
                TargetId = target.Id,
                HomeworkId = target.HomeworkId,
                Title = target.Title,
                GroupName = target.GroupName,
                LessonDate = target.LessonDate,
                OpensAt = target.OpensAt,
                ClosesAt = target.ClosesAt,
                Rows = rows,
            };
        }

        public async Task<Result<SubmissionReviewDto>> GetSubmissionAsync(int submissionId)
        {
            var submission = await _database.HomeworkSubmissions.AsNoTracking()
                .Include(s => s.Target).ThenInclude(t => t.Homework)
                .Include(s => s.Student).ThenInclude(s => s.User)
                .FirstOrDefaultAsync(s => s.Id == submissionId);
            if (submission is null)
                return ExamErrors.SubmissionNotFound;

            var items = await HomeworkReview.LoadAsync(_database, submission.Target.HomeworkId, submission.Id, includeAi: true);
            return new SubmissionReviewDto
            {
                SubmissionId = submission.Id,
                TargetId = submission.TargetId,
                Title = submission.Target.Homework.Title,
                StudentName = submission.Student.User.FullName,
                State = HomeworkRules.StateOf(UtcNow(), submission.Target.OpensAt, submission.Target.ClosesAt, submission.Status),
                SubmittedAt = submission.SubmittedAt,
                Score = submission.Score,
                MaxScore = submission.MaxScore,
                Answers = items,
            };
        }

        public async Task<Result<SubmissionReviewDto>> GradeAnswerAsync(int answerId, decimal points)
        {
            var answer = await _database.HomeworkAnswers
                .Include(a => a.Question)
                .Include(a => a.Submission)
                .FirstOrDefaultAsync(a => a.Id == answerId);
            if (answer is null)
                return ExamErrors.AnswerNotFound;
            if (answer.Submission.Status == SubmissionStatus.InProgress)
                return ExamErrors.NotSubmittedYet;
            if (answer.Question.Type is QuestionType.MultipleChoice or QuestionType.TrueFalse)
                return ExamErrors.AutoGraded;

            var max = await _database.HomeworkQuestions
                .Where(q => q.HomeworkId == _database.HomeworkTargets.Where(t => t.Id == answer.Submission.TargetId).Select(t => t.HomeworkId).First() && q.QuestionId == answer.QuestionId)
                .Select(q => q.Points)
                .FirstAsync();
            if (points > max)
                return ExamErrors.PointsTooHigh(max);

            answer.AwardedPoints = Math.Round(points, 2);
            answer.GradedByUserId = _currentUser.TenantUserId;
            answer.GradedAt = UtcNow();
            await _database.SaveChangesAsync();

            await RecalculateAsync(answer.SubmissionId);
            return await GetSubmissionAsync(answer.SubmissionId);
        }

        public async Task<Result<SubmissionReviewDto>> ApproveAsync(int submissionId)
        {
            var submission = await _database.HomeworkSubmissions.Include(s => s.Answers).FirstOrDefaultAsync(s => s.Id == submissionId);
            if (submission is null)
                return ExamErrors.SubmissionNotFound;
            if (submission.Status == SubmissionStatus.InProgress)
                return ExamErrors.NotSubmittedYet;
            if (submission.Status == SubmissionStatus.Approved)
                return ExamErrors.AlreadyApproved;
            if (submission.Answers.Any(a => a.AwardedPoints is null))
                return ExamErrors.StillUngraded;

            submission.Score = submission.Answers.Sum(a => a.AwardedPoints!.Value);
            submission.Status = SubmissionStatus.Approved;
            submission.ApprovedAt = UtcNow();
            submission.ApprovedByUserId = _currentUser.TenantUserId;
            await _database.SaveChangesAsync();
            return await GetSubmissionAsync(submissionId);
        }

        public async Task<Result<QuestionImageFile>> GetPhotoAsync(int photoId)
        {
            var photo = await _database.AnswerPhotos.AsNoTracking()
                .Where(p => p.Id == photoId)
                .Select(p => new QuestionImageFile { ContentType = p.ContentType, Data = p.Data })
                .FirstOrDefaultAsync();
            if (photo is null)
                return ExamErrors.ImageNotFound;
            return photo;
        }

        public async Task<Result<TargetSubmissionsDto>> ReopenAsync(int targetId, int studentId, int hours)
        {
            var target = await _database.HomeworkTargets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == targetId);
            if (target is null)
                return ExamErrors.HomeworkNotFound;
            var inGroup = await _database.Students.AnyAsync(s => s.Id == studentId && s.GroupId == target.GroupId);
            if (!inGroup)
                return ExamErrors.StudentNotInGroup;

            var submission = await _database.HomeworkSubmissions.AsNoTracking().FirstOrDefaultAsync(s => s.TargetId == targetId && s.StudentId == studentId);
            if (submission is not null && submission.Status != SubmissionStatus.InProgress)
                return ExamErrors.AlreadyHandedIn;

            var extension = await _database.HomeworkExtensions.FirstOrDefaultAsync(e => e.TargetId == targetId && e.StudentId == studentId);
            if (extension is null)
            {
                extension = new HomeworkExtension { TargetId = targetId, StudentId = studentId };
                _database.HomeworkExtensions.Add(extension);
            }
            // Never before the homework opens, so a lesson that has not happened yet keeps its own opening time.
            var from = UtcNow() > target.OpensAt ? UtcNow() : target.OpensAt;
            extension.ClosesAt = from.AddHours(hours);
            extension.GrantedByUserId = _currentUser.TenantUserId;
            await _database.SaveChangesAsync();
            return await GetSubmissionsAsync(targetId);
        }

        public async Task<Result<TargetSubmissionsDto>> ResetQuizAsync(int submissionId)
        {
            var submission = await _database.HomeworkSubmissions.Include(s => s.QuizAttempts).FirstOrDefaultAsync(s => s.Id == submissionId);
            if (submission is null)
                return ExamErrors.SubmissionNotFound;

            // The tries are removed, so the student starts the quiz again with all the tries (and new questions).
            _database.QuizAttempts.RemoveRange(submission.QuizAttempts);
            await _database.SaveChangesAsync();
            return await GetSubmissionsAsync(submission.TargetId);
        }

        private async Task RecalculateAsync(int submissionId)
        {
            var submission = await _database.HomeworkSubmissions.Include(s => s.Answers).FirstAsync(s => s.Id == submissionId);
            submission.Score = HomeworkRules.Total(submission.Answers.Select(a => a.AwardedPoints));
            await _database.SaveChangesAsync();
        }

        private async Task<List<HomeworkDto>> ListForIdAsync(int homeworkId)
        {
            var all = await ListAsync(null);
            return all.Where(h => h.Id == homeworkId).ToList();
        }

        private DateTime UtcNow()
        {
            return _clock.GetUtcNow().UtcDateTime;
        }
    }

    // One homework's questions with one student's answers. Shared by the staff review and the student's result.
    public static class HomeworkReview
    {
        // includeAi: the AI's suggestions are for the staff only (A10).
        public static async Task<List<AnswerReviewDto>> LoadAsync(IELearningDbContext database, int homeworkId, int? submissionId, bool includeAi = false)
        {
            var questions = await database.HomeworkQuestions.AsNoTracking()
                .Where(q => q.HomeworkId == homeworkId)
                .OrderBy(q => q.SortOrder)
                .Select(q => new
                {
                    q.QuestionId,
                    q.Points,
                    q.Question.Type,
                    q.Question.Text,
                    q.Question.ImageId,
                    q.Question.CorrectAnswer,
                    q.Question.ModelAnswer,
                    Choices = q.Question.Choices.OrderBy(c => c.SortOrder).Select(c => new QuestionChoiceDto { Text = c.Text, IsCorrect = c.IsCorrect }).ToList(),
                })
                .ToListAsync();
            var answers = submissionId is null
                ? []
                : await database.HomeworkAnswers.AsNoTracking().Where(a => a.SubmissionId == submissionId).ToListAsync();

            return questions.Select(q =>
            {
                var answer = answers.FirstOrDefault(a => a.QuestionId == q.QuestionId);
                return new AnswerReviewDto
                {
                    QuestionId = q.QuestionId,
                    AnswerId = answer?.Id,
                    Type = (QuestionKind)q.Type,
                    Text = q.Text,
                    ImageId = q.ImageId,
                    Points = q.Points,
                    Choices = q.Choices,
                    CorrectAnswer = q.CorrectAnswer,
                    ModelAnswer = q.ModelAnswer,
                    ChoiceNumber = answer?.ChoiceNumber,
                    TrueFalse = answer?.TrueFalse,
                    AnswerText = answer?.Text,
                    PhotoId = answer?.PhotoId,
                    AwardedPoints = answer?.AwardedPoints,
                    GradedAutomatically = q.Type is QuestionType.MultipleChoice or QuestionType.TrueFalse,
                    AiPoints = includeAi ? answer?.AiPoints : null,
                    AiReason = includeAi ? answer?.AiReason : null,
                };
            }).ToList();
        }
    }
}
