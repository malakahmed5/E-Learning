using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Groups;
using ELearning.Services.Abstraction;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Exams;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Exams
{
    // Online exams, staff side (decisions E8, E10, E11, E12, E17): make an exam for groups of one year,
    // with fixed questions or rules that give each student their own questions; follow the results,
    // grade written and photo answers, approve, and see the honour board.
    public class ExamService : IExamService
    {
        private readonly IELearningDbContext _database;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _clock;
        private readonly ELearning.Services.Messaging.ParentMessageHooks _messages;

        public ExamService(IELearningDbContext database, ICurrentUser currentUser, TimeProvider clock, ELearning.Services.Messaging.ParentMessageHooks messages)
        {
            _database = database;
            _currentUser = currentUser;
            _clock = clock;
            _messages = messages;
        }

        public async Task<Result<ExamDto>> CreateAsync(CreateExamRequest request)
        {
            var groupIds = request.GroupIds.Distinct().ToList();
            var groups = await _database.Groups.Where(g => groupIds.Contains(g.Id)).ToListAsync();
            if (groups.Count != groupIds.Count)
                return ExamErrors.GroupNotFound;
            if (groups.Select(g => g.GradeLevel).Distinct().Count() != 1)
                return ExamErrors.GroupsOfOneYear;
            var grade = groups[0].GradeLevel;

            var ways = (request.Questions.Count > 0 ? 1 : 0) + (request.Rules.Count > 0 ? 1 : 0) + (request.PaperId is not null ? 1 : 0);
            if (ways != 1)
                return ExamErrors.ExamQuestionsOrRules;
            if (request.PaperId is not null)
            {
                if (!await _database.ExamPapers.AnyAsync(p => p.Id == request.PaperId) || await _database.Exams.AnyAsync(e => e.PaperId == request.PaperId))
                    return ExamErrors.PaperNotFound;
                var sheetError = AnswerSheet.Check(request.AnswerSheet);
                if (sheetError is not null)
                    return sheetError;
            }

            var startsAt = DateTime.SpecifyKind(request.StartsAt, DateTimeKind.Utc);
            var endsAt = request.Timing == ExamTimingKind.FixedTime
                ? startsAt.AddMinutes(request.DurationMinutes)
                : DateTime.SpecifyKind(request.EndsAt ?? default, DateTimeKind.Utc);
            if (endsAt <= startsAt)
                return ExamErrors.ExamWindow;

            var exam = new Exam
            {
                Title = request.Title.Trim(),
                GradeLevel = grade,
                Timing = (ExamTiming)request.Timing,
                StartsAt = startsAt,
                EndsAt = endsAt,
                DurationMinutes = request.DurationMinutes,
                MaxAttempts = request.MaxAttempts,
                // A PDF's questions are in the order of the file.
                ShuffleQuestions = request.PaperId is null && request.ShuffleQuestions,
                ShuffleChoices = request.PaperId is null && request.ShuffleChoices,
                PaperId = request.PaperId,
            };
            foreach (var group in groups)
                exam.Groups.Add(new ExamGroup { GroupId = group.Id });

            if (request.PaperId is not null)
            {
                var order = 1;
                foreach (var question in AnswerSheet.Build(request.AnswerSheet, grade))
                    exam.Questions.Add(new ExamQuestion { Question = question, SortOrder = order++, Points = question.Points });
            }
            else if (request.Questions.Count > 0)
            {
                var ids = request.Questions.Select(q => q.QuestionId).Distinct().ToList();
                var questions = await _database.Questions.Where(q => ids.Contains(q.Id) && !q.IsArchived && !q.IsAnswerSheet && q.GradeLevel == grade).ToListAsync();
                if (questions.Count != ids.Count)
                    return ExamErrors.QuestionsNotUsable;
                var order = 1;
                foreach (var input in request.Questions.DistinctBy(q => q.QuestionId))
                    exam.Questions.Add(new ExamQuestion { QuestionId = input.QuestionId, SortOrder = order++, Points = input.Points ?? questions.Single(q => q.Id == input.QuestionId).Points });
            }
            else
            {
                foreach (var rule in request.Rules)
                {
                    var chapter = await _database.Chapters.AsNoTracking().FirstOrDefaultAsync(c => c.Id == rule.ChapterId && c.GradeLevel == grade);
                    if (chapter is null)
                        return ExamErrors.ChapterNotFound;
                    if (rule.TopicId is not null && !await _database.Topics.AnyAsync(t => t.Id == rule.TopicId && t.ChapterId == chapter.Id))
                        return ExamErrors.TopicOtherChapter;

                    var available = await PoolOf(rule.ChapterId, rule.TopicId, (QuestionDifficulty)rule.Difficulty).CountAsync();
                    if (available < rule.Count)
                        return ExamErrors.ExamRuleNotEnough(chapter.Name, available);
                    exam.Rules.Add(new ExamRule
                    {
                        ChapterId = rule.ChapterId,
                        TopicId = rule.TopicId,
                        Difficulty = (QuestionDifficulty)rule.Difficulty,
                        Count = rule.Count,
                        PointsEach = rule.PointsEach,
                    });
                }
            }

            _database.Exams.Add(exam);
            await _database.SaveChangesAsync();
            return (await ListAsync(null)).Single(e => e.Id == exam.Id);
        }

        // The questions a rule may draw from: in use, of the chapter (and topic), of that difficulty.
        internal IQueryable<Question> PoolOf(int chapterId, int? topicId, QuestionDifficulty difficulty)
        {
            return _database.Questions.Where(q => q.ChapterId == chapterId && !q.IsArchived && q.Difficulty == difficulty
                                                  && (topicId == null || q.TopicId == topicId));
        }

        public async Task<List<ExamDto>> ListAsync(int? groupId)
        {
            await ExamGrading.FinishExpiredAsync(_database, UtcNow(), examId: null, studentId: null);

            var exams = _database.Exams.AsNoTracking();
            if (groupId is not null)
                exams = exams.Where(e => e.Groups.Any(g => g.GroupId == groupId));

            var now = UtcNow();
            var list = await exams
                .OrderByDescending(e => e.StartsAt).ThenByDescending(e => e.Id)
                .Take(200)
                .Select(e => new
                {
                    e.Id,
                    e.Title,
                    e.GradeLevel,
                    e.Timing,
                    e.StartsAt,
                    e.EndsAt,
                    e.DurationMinutes,
                    e.MaxAttempts,
                    e.ShuffleQuestions,
                    e.ShuffleChoices,
                    Random = e.Rules.Any(),
                    HasPaper = e.PaperId != null,
                    QuestionCount = e.Questions.Count + e.Rules.Sum(r => r.Count),
                    MaxScore = e.Questions.Sum(q => q.Points) + e.Rules.Sum(r => r.Count * r.PointsEach),
                    Groups = e.Groups.Select(g => new ExamGroupDto { GroupId = g.GroupId, GroupName = g.Group.Name }).ToList(),
                    Students = _database.Students.Count(s => s.User.IsActive && e.Groups.Any(g => g.GroupId == s.GroupId)),
                    Submitted = e.Attempts.Where(a => a.Status != SubmissionStatus.InProgress).Select(a => a.StudentId).Distinct().Count(),
                    Waiting = e.Attempts.Count(a => a.Status == SubmissionStatus.Submitted),
                })
                .ToListAsync();

            return list.Select(e => new ExamDto
            {
                Id = e.Id,
                Title = e.Title,
                GradeLevel = (int)e.GradeLevel,
                Timing = (ExamTimingKind)e.Timing,
                StartsAt = e.StartsAt,
                EndsAt = e.EndsAt,
                DurationMinutes = e.DurationMinutes,
                MaxAttempts = e.MaxAttempts,
                ShuffleQuestions = e.ShuffleQuestions,
                ShuffleChoices = e.ShuffleChoices,
                RandomQuestions = e.Random,
                HasPaper = e.HasPaper,
                QuestionCount = e.QuestionCount,
                MaxScore = e.MaxScore,
                Phase = ExamRules.PhaseOf(now, e.StartsAt, e.EndsAt),
                Groups = e.Groups.OrderBy(g => g.GroupName).ToList(),
                Students = e.Students,
                Submitted = e.Submitted,
                Waiting = e.Waiting,
            }).ToList();
        }

        public async Task<Result> DeleteAsync(int examId)
        {
            var exam = await _database.Exams.FirstOrDefaultAsync(e => e.Id == examId);
            if (exam is null)
                return ExamErrors.ExamNotFound;
            if (await _database.ExamAttempts.AnyAsync(a => a.ExamId == examId))
                return ExamErrors.ExamHasAttempts;
            // A PDF exam takes its answer sheet and its file with it (they belong to no other exam).
            var sheet = await _database.Questions.Where(q => q.IsAnswerSheet && _database.ExamQuestions.Any(x => x.ExamId == examId && x.QuestionId == q.Id)).ToListAsync();
            var paper = exam.PaperId is null ? null : await _database.ExamPapers.FirstOrDefaultAsync(p => p.Id == exam.PaperId);
            _database.Exams.Remove(exam);
            await _database.SaveChangesAsync();
            _database.Questions.RemoveRange(sheet);
            if (paper is not null)
                _database.ExamPapers.Remove(paper);
            await _database.SaveChangesAsync();
            return Result.Ok();
        }

        public const int MaxPaperBytes = 20 * 1024 * 1024;

        // Only real PDF files (read from the bytes, not the name).
        public async Task<Result<UploadedImageDto>> SavePaperAsync(string fileName, byte[] data)
        {
            if (data.Length == 0 || data.Length > MaxPaperBytes)
                return ExamErrors.PaperTooLarge;
            if (!AnswerSheet.IsPdf(data))
                return ExamErrors.PaperType;
            var name = Path.GetFileName(fileName ?? "").Trim();
            if (name.Length == 0)
                name = "exam.pdf";
            if (name.Length > 200)
                name = name[^200..];
            var paper = new ExamPaper { FileName = name, Data = data };
            _database.ExamPapers.Add(paper);
            await _database.SaveChangesAsync();
            return new UploadedImageDto { Id = paper.Id };
        }

        public async Task<Result<ExamPaperFile>> GetPaperAsync(int examId)
        {
            var paper = await _database.Exams.AsNoTracking()
                .Where(e => e.Id == examId && e.Paper != null)
                .Select(e => new ExamPaperFile { FileName = e.Paper!.FileName, Data = e.Paper.Data })
                .FirstOrDefaultAsync();
            if (paper is null)
                return ExamErrors.PaperNotFound;
            return paper;
        }

        public async Task<Result<ExamResultsDto>> GetResultsAsync(int examId)
        {
            var exam = (await ListAsync(null)).FirstOrDefault(e => e.Id == examId);
            if (exam is null)
                return ExamErrors.ExamNotFound;

            var groupIds = exam.Groups.Select(g => g.GroupId).ToList();
            var students = await _database.Students.AsNoTracking()
                .Where(s => s.User.IsActive && groupIds.Contains(s.GroupId))
                .Select(s => new { s.Id, s.User.FullName, GroupName = s.Group.Name })
                .ToListAsync();
            var attempts = await _database.ExamAttempts.AsNoTracking()
                .Where(a => a.ExamId == examId)
                .Select(a => new
                {
                    a.Id,
                    a.StudentId,
                    a.AttemptNumber,
                    a.Status,
                    a.DeadlineAt,
                    a.Score,
                    a.MaxScore,
                    a.LeftPageCount,
                    a.TimedOut,
                    StudentName = a.Student.User.FullName,
                    GroupName = a.Student.Group.Name,
                    Ungraded = a.Questions.Count(q => q.AwardedPoints == null),
                })
                .ToListAsync();

            var now = UtcNow();
            var everyone = students.Select(s => (s.Id, s.FullName, s.GroupName))
                .Concat(attempts.Where(a => students.All(s => s.Id != a.StudentId)).Select(a => (Id: a.StudentId, FullName: a.StudentName, a.GroupName)))
                .DistinctBy(s => s.Id)
                .OrderBy(s => s.FullName);

            var rows = everyone.Select(s =>
            {
                var mine = attempts.Where(a => a.StudentId == s.Id).OrderBy(a => a.AttemptNumber).ToList();
                var shown = mine.Where(a => a.Status == SubmissionStatus.Approved).OrderByDescending(a => a.Score).FirstOrDefault() ?? mine.LastOrDefault();
                return new ExamResultRowDto
                {
                    StudentId = s.Id,
                    StudentName = s.FullName,
                    GroupName = s.GroupName,
                    State = ExamRules.StateOf(now, exam.StartsAt, exam.EndsAt, exam.MaxAttempts, mine.Select(a => (a.Status, a.DeadlineAt)).ToList()),
                    AttemptId = shown?.Id,
                    Attempts = mine.Count,
                    Score = shown?.Score,
                    MaxScore = shown?.MaxScore ?? exam.MaxScore,
                    Ungraded = shown?.Status == SubmissionStatus.Submitted ? shown.Ungraded : 0,
                    LeftPageCount = mine.Sum(a => a.LeftPageCount),
                    TimedOut = shown?.TimedOut ?? false,
                };
            }).ToList();

            return new ExamResultsDto { Exam = exam, Rows = rows };
        }

        public async Task<Result<AttemptReviewDto>> GetAttemptAsync(int attemptId)
        {
            await ExamGrading.FinishExpiredAsync(_database, UtcNow(), examId: null, studentId: null);
            var attempt = await _database.ExamAttempts.AsNoTracking()
                .Include(a => a.Exam)
                .Include(a => a.Student).ThenInclude(s => s.User)
                .Include(a => a.PageEvents)
                .FirstOrDefaultAsync(a => a.Id == attemptId);
            if (attempt is null)
                return ExamErrors.AttemptNotFound;

            return new AttemptReviewDto
            {
                AttemptId = attempt.Id,
                ExamId = attempt.ExamId,
                Title = attempt.Exam.Title,
                StudentName = attempt.Student.User.FullName,
                AttemptNumber = attempt.AttemptNumber,
                State = attempt.Status switch
                {
                    SubmissionStatus.Approved => StudentHomeworkState.Approved,
                    SubmissionStatus.Submitted => StudentHomeworkState.Submitted,
                    _ => StudentHomeworkState.Open,
                },
                StartedAt = attempt.StartedAt,
                SubmittedAt = attempt.SubmittedAt,
                TimedOut = attempt.TimedOut,
                Score = attempt.Score,
                MaxScore = attempt.MaxScore,
                LeftPageCount = attempt.LeftPageCount,
                LeftAt = attempt.PageEvents.Where(e => e.Left).OrderBy(e => e.At).Select(e => e.At).ToList(),
                Answers = await ExamGrading.ReviewAsync(_database, attempt.Id),
            };
        }

        public async Task<Result<AttemptReviewDto>> GradeAnswerAsync(int answerId, decimal points)
        {
            var answer = await _database.ExamAttemptQuestions.Include(q => q.Question).Include(q => q.Attempt).FirstOrDefaultAsync(q => q.Id == answerId);
            if (answer is null)
                return ExamErrors.AnswerNotFound;
            if (answer.Attempt.Status == SubmissionStatus.InProgress)
                return ExamErrors.NotSubmittedYet;
            if (answer.Question.Type is QuestionType.MultipleChoice or QuestionType.TrueFalse)
                return ExamErrors.AutoGraded;
            if (points > answer.Points)
                return ExamErrors.PointsTooHigh(answer.Points);

            answer.AwardedPoints = Math.Round(points, 2);
            answer.GradedByUserId = _currentUser.TenantUserId;
            answer.GradedAt = UtcNow();
            await _database.SaveChangesAsync();

            var attempt = await _database.ExamAttempts.Include(a => a.Questions).FirstAsync(a => a.Id == answer.AttemptId);
            attempt.Score = HomeworkRules.Total(attempt.Questions.Select(q => q.AwardedPoints));
            await _database.SaveChangesAsync();
            return await GetAttemptAsync(answer.AttemptId);
        }

        public async Task<Result<AttemptReviewDto>> ApproveAsync(int attemptId)
        {
            await ExamGrading.FinishExpiredAsync(_database, UtcNow(), examId: null, studentId: null);
            var attempt = await _database.ExamAttempts.Include(a => a.Questions).FirstOrDefaultAsync(a => a.Id == attemptId);
            if (attempt is null)
                return ExamErrors.AttemptNotFound;
            if (attempt.Status == SubmissionStatus.InProgress)
                return ExamErrors.NotSubmittedYet;
            if (attempt.Status == SubmissionStatus.Approved)
                return ExamErrors.AlreadyApproved;
            if (attempt.Questions.Any(q => q.AwardedPoints is null))
                return ExamErrors.StillUngraded;

            attempt.Score = attempt.Questions.Sum(q => q.AwardedPoints!.Value);
            attempt.Status = SubmissionStatus.Approved;
            attempt.ApprovedAt = UtcNow();
            attempt.ApprovedByUserId = _currentUser.TenantUserId;
            await _database.SaveChangesAsync();

            // Module 8 (W6, E16): the grade to the parent on WhatsApp after approval.
            var title = await _database.Exams.Where(e => e.Id == attempt.ExamId).Select(e => e.Title).FirstAsync();
            await _messages.ExamApprovedAsync(attempt.StudentId, attempt.ExamId, title, attempt.Score.Value, attempt.MaxScore);
            return await GetAttemptAsync(attemptId);
        }

        public async Task<Result<List<HonourEntryDto>>> HonourBoardAsync(int examId)
        {
            if (!await _database.Exams.AnyAsync(e => e.Id == examId))
                return ExamErrors.ExamNotFound;
            return await ExamGrading.HonourBoardAsync(_database, examId);
        }

        private DateTime UtcNow()
        {
            return _clock.GetUtcNow().UtcDateTime;
        }
    }

    // Shared by the staff and the student sides.
    public static class ExamGrading
    {
        // An attempt whose time ran out is handed in automatically (with what was saved), the first time anyone looks.
        public static async Task FinishExpiredAsync(IELearningDbContext database, DateTime now, int? examId, int? studentId)
        {
            var expired = await database.ExamAttempts
                .Include(a => a.Questions).ThenInclude(q => q.Question).ThenInclude(q => q.Choices)
                .Where(a => a.Status == SubmissionStatus.InProgress && a.DeadlineAt <= now
                            && (examId == null || a.ExamId == examId) && (studentId == null || a.StudentId == studentId))
                .Take(200)
                .ToListAsync();
            if (expired.Count == 0)
                return;
            foreach (var attempt in expired)
                HandIn(attempt, now, timedOut: true);
            await database.SaveChangesAsync();
        }

        public static void HandIn(ExamAttempt attempt, DateTime now, bool timedOut)
        {
            foreach (var item in attempt.Questions)
            {
                var answer = new HomeworkAnswer { ChoiceNumber = item.ChoiceNumber, TrueFalse = item.TrueFalse, Text = item.Text, PhotoId = item.PhotoId };
                item.AwardedPoints = HomeworkRules.AutoGrade(item.Question, item.Points, answer);
                if (item.AwardedPoints is not null)
                    item.GradedAt = now;
            }
            attempt.Status = SubmissionStatus.Submitted;
            attempt.SubmittedAt = timedOut ? attempt.DeadlineAt : now;
            attempt.TimedOut = timedOut;
            attempt.Score = HomeworkRules.Total(attempt.Questions.Select(q => q.AwardedPoints));
        }

        public static async Task<List<AnswerReviewDto>> ReviewAsync(IELearningDbContext database, int attemptId)
        {
            var items = await database.ExamAttemptQuestions.AsNoTracking()
                .Where(q => q.AttemptId == attemptId)
                .OrderBy(q => q.SortOrder)
                .Select(q => new
                {
                    q.Id,
                    q.QuestionId,
                    q.Points,
                    q.Question.Type,
                    QuestionText = q.Question.Text,
                    q.Question.ImageId,
                    q.Question.CorrectAnswer,
                    q.Question.ModelAnswer,
                    Choices = q.Question.Choices.OrderBy(c => c.SortOrder).Select(c => new QuestionChoiceDto { Text = c.Text, IsCorrect = c.IsCorrect }).ToList(),
                    q.ChoiceNumber,
                    q.TrueFalse,
                    AnswerText = q.Text,
                    q.PhotoId,
                    q.AwardedPoints,
                    q.AiPoints,
                    q.AiReason,
                })
                .ToListAsync();
            return items.Select(q => new AnswerReviewDto
            {
                QuestionId = q.QuestionId,
                AnswerId = q.Id,
                Type = (QuestionKind)q.Type,
                Text = q.QuestionText,
                ImageId = q.ImageId,
                Points = q.Points,
                Choices = q.Choices,
                CorrectAnswer = q.CorrectAnswer,
                ModelAnswer = q.ModelAnswer,
                ChoiceNumber = q.ChoiceNumber,
                TrueFalse = q.TrueFalse,
                AnswerText = q.AnswerText,
                PhotoId = q.PhotoId,
                AwardedPoints = q.AwardedPoints,
                GradedAutomatically = q.Type is QuestionType.MultipleChoice or QuestionType.TrueFalse,
                // Staff only: this review is never sent to students.
                AiPoints = q.AiPoints,
                AiReason = q.AiReason,
            }).ToList();
        }

        // E17: the top students of an exam (best approved attempt each); hidden students are left out.
        public static async Task<List<HonourEntryDto>> HonourBoardAsync(IELearningDbContext database, int examId)
        {
            var best = await database.ExamAttempts.AsNoTracking()
                .Where(a => a.ExamId == examId && a.Status == SubmissionStatus.Approved && a.Score != null && !a.Student.HideFromHonorBoard && a.Student.User.IsActive)
                .GroupBy(a => new { a.StudentId, a.Student.User.FullName })
                .Select(g => new { g.Key.FullName, Score = g.Max(a => a.Score!.Value), MaxScore = g.Max(a => a.MaxScore) })
                .OrderByDescending(x => x.Score).ThenBy(x => x.FullName)
                .Take(10)
                .ToListAsync();

            var list = new List<HonourEntryDto>();
            for (var i = 0; i < best.Count; i++)
            {
                // Equal scores share a place: 1, 2, 2, 4.
                var rank = i > 0 && best[i].Score == best[i - 1].Score ? list[i - 1].Rank : i + 1;
                list.Add(new HonourEntryDto { Rank = rank, StudentName = best[i].FullName, Score = best[i].Score, MaxScore = best[i].MaxScore });
            }
            return list;
        }
    }
}
