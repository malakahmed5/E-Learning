using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Students;
using ELearning.Services.Abstraction;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Exams;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Exams
{
    // Online exams, student side (decisions E8, E10, E11, E17). The questions of each attempt are fixed when it starts:
    // in a shuffled order, with shuffled choices, and with the student's own questions when the exam uses rules.
    // The time is kept by the server; when it runs out the attempt is handed in with what was saved.
    public class MyExamService : IMyExamService
    {
        private readonly IELearningDbContext _database;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _clock;

        public MyExamService(IELearningDbContext database, ICurrentUser currentUser, TimeProvider clock)
        {
            _database = database;
            _currentUser = currentUser;
            _clock = clock;
        }

        public async Task<Result<List<MyExamItemDto>>> ListAsync()
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var student = me.Value;
            var now = UtcNow();
            await ExamGrading.FinishExpiredAsync(_database, now, examId: null, studentId: student.Id);

            var exams = await _database.Exams.AsNoTracking()
                .Where(e => e.Groups.Any(g => g.GroupId == student.GroupId) || e.Attempts.Any(a => a.StudentId == student.Id))
                .OrderByDescending(e => e.StartsAt)
                .Take(100)
                .Select(e => new
                {
                    e.Id,
                    e.Title,
                    e.Timing,
                    e.StartsAt,
                    e.EndsAt,
                    e.DurationMinutes,
                    e.MaxAttempts,
                    QuestionCount = e.Questions.Count + e.Rules.Sum(r => r.Count),
                    MaxScore = e.Questions.Sum(q => q.Points) + e.Rules.Sum(r => r.Count * r.PointsEach),
                    Attempts = e.Attempts.Where(a => a.StudentId == student.Id).OrderBy(a => a.AttemptNumber)
                        .Select(a => new { a.Id, a.Status, a.DeadlineAt, a.Score }).ToList(),
                })
                .ToListAsync();

            return exams.Select(e =>
            {
                var attempts = e.Attempts.Select(a => (a.Status, Deadline: a.DeadlineAt)).ToList();
                var open = e.Attempts.FirstOrDefault(a => a.Status == SubmissionStatus.InProgress && a.DeadlineAt > now);
                var phase = ExamRules.PhaseOf(now, e.StartsAt, e.EndsAt);
                return new MyExamItemDto
                {
                    ExamId = e.Id,
                    Title = e.Title,
                    Timing = (ExamTimingKind)e.Timing,
                    StartsAt = e.StartsAt,
                    EndsAt = e.EndsAt,
                    DurationMinutes = e.DurationMinutes,
                    QuestionCount = e.QuestionCount,
                    MaxScore = e.MaxScore,
                    State = ExamRules.StateOf(now, e.StartsAt, e.EndsAt, e.MaxAttempts, attempts),
                    AttemptsUsed = e.Attempts.Count,
                    MaxAttempts = e.MaxAttempts,
                    CanStart = open is null && phase == ExamPhase.Running && e.Attempts.Count < e.MaxAttempts,
                    OpenAttemptId = open?.Id,
                    LastAttemptId = e.Attempts.LastOrDefault(a => a.Status != SubmissionStatus.InProgress)?.Id,
                    BestScore = e.Attempts.Where(a => a.Status == SubmissionStatus.Approved).Max(a => a.Score),
                };
            }).ToList();
        }

        public async Task<Result<ExamSessionDto>> StartAsync(int examId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var student = me.Value;
            var now = UtcNow();
            await ExamGrading.FinishExpiredAsync(_database, now, examId, student.Id);

            var exam = await _database.Exams
                .Include(e => e.Questions)
                .Include(e => e.Rules)
                .FirstOrDefaultAsync(e => e.Id == examId && e.Groups.Any(g => g.GroupId == student.GroupId));
            if (exam is null)
                return ExamErrors.ExamNotForYou;

            // A running attempt continues (same questions, same clock): leaving and coming back gives nothing new.
            var running = await _database.ExamAttempts.FirstOrDefaultAsync(a => a.ExamId == examId && a.StudentId == student.Id
                                                                               && a.Status == SubmissionStatus.InProgress && a.DeadlineAt > now);
            if (running is not null)
                return await SessionAsync(running.Id);

            var phase = ExamRules.PhaseOf(now, exam.StartsAt, exam.EndsAt);
            if (phase == ExamPhase.Upcoming)
                return ExamErrors.ExamNotStarted;
            if (phase == ExamPhase.Ended)
                return ExamErrors.ExamEnded;
            var used = await _database.ExamAttempts.CountAsync(a => a.ExamId == examId && a.StudentId == student.Id);
            if (used >= exam.MaxAttempts)
                return ExamErrors.ExamNoAttemptsLeft;

            var picked = await PickQuestionsAsync(exam);
            var order = exam.ShuffleQuestions ? ExamRules.Shuffle(picked.Count, Random.Shared) : Enumerable.Range(1, picked.Count).ToList();
            var choiceCounts = await _database.QuestionChoices
                .Where(c => picked.Select(p => p.QuestionId).Contains(c.QuestionId))
                .GroupBy(c => c.QuestionId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);

            var attempt = new ExamAttempt
            {
                ExamId = exam.Id,
                StudentId = student.Id,
                AttemptNumber = used + 1,
                StartedAt = now,
                DeadlineAt = ExamRules.DeadlineFor(exam.Timing, exam.StartsAt, exam.EndsAt, exam.DurationMinutes, now),
                MaxScore = picked.Sum(p => p.Points),
            };
            for (var position = 0; position < order.Count; position++)
            {
                var (questionId, points) = picked[order[position] - 1];
                var choices = choiceCounts.GetValueOrDefault(questionId);
                attempt.Questions.Add(new ExamAttemptQuestion
                {
                    QuestionId = questionId,
                    Points = points,
                    SortOrder = position + 1,
                    ChoiceOrder = choices > 0 && exam.ShuffleChoices ? string.Join(",", ExamRules.Shuffle(choices, Random.Shared)) : null,
                });
            }
            _database.ExamAttempts.Add(attempt);

            try
            {
                await _database.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Started twice at the same moment (two tabs): continue the attempt that was saved.
                _database.ChangeTracker.Clear();
                var saved = await _database.ExamAttempts.FirstAsync(a => a.ExamId == examId && a.StudentId == student.Id && a.Status == SubmissionStatus.InProgress);
                return await SessionAsync(saved.Id);
            }
            return await SessionAsync(attempt.Id);
        }

        // Fixed questions, or for each rule its own random questions (never the same question twice in one attempt).
        private async Task<List<(int QuestionId, int Points)>> PickQuestionsAsync(Exam exam)
        {
            if (exam.Questions.Count > 0)
                return exam.Questions.OrderBy(q => q.SortOrder).Select(q => (q.QuestionId, q.Points)).ToList();

            var picked = new List<(int, int)>();
            foreach (var rule in exam.Rules.OrderBy(r => r.Id))
            {
                var taken = picked.Select(p => p.Item1).ToList();
                var pool = await _database.Questions
                    .Where(q => q.ChapterId == rule.ChapterId && !q.IsArchived && q.Difficulty == rule.Difficulty
                                && (rule.TopicId == null || q.TopicId == rule.TopicId) && !taken.Contains(q.Id))
                    .Select(q => q.Id)
                    .ToListAsync();
                foreach (var id in pool.OrderBy(_ => Random.Shared.Next()).Take(rule.Count))
                    picked.Add((id, rule.PointsEach));
            }
            return picked;
        }

        public async Task<Result<ExamSessionDto>> GetAttemptAsync(int attemptId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            await ExamGrading.FinishExpiredAsync(_database, UtcNow(), examId: null, studentId: me.Value.Id);
            if (!await _database.ExamAttempts.AnyAsync(a => a.Id == attemptId && a.StudentId == me.Value.Id))
                return ExamErrors.AttemptNotFound;
            return await SessionAsync(attemptId);
        }

        public async Task<Result<ExamSessionDto>> SaveAnswerAsync(int attemptId, int questionId, SaveAnswerRequest request)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var attempt = await OpenAttemptAsync(attemptId, me.Value);
            if (attempt.IsFailure)
                return attempt.Errors[0];

            var item = await _database.ExamAttemptQuestions
                .Include(q => q.Question).ThenInclude(q => q.Choices)
                .FirstOrDefaultAsync(q => q.AttemptId == attemptId && q.QuestionId == questionId);
            if (item is null)
                return ExamErrors.QuestionNotInHomework;

            var fits = item.Question.Type switch
            {
                QuestionType.MultipleChoice => request.TrueFalse is null && request.Text is null && request.PhotoId is null
                                               && (request.ChoiceNumber is null || request.ChoiceNumber <= item.Question.Choices.Count),
                QuestionType.TrueFalse => request.ChoiceNumber is null && request.Text is null && request.PhotoId is null,
                QuestionType.Written => request.ChoiceNumber is null && request.TrueFalse is null && request.PhotoId is null,
                QuestionType.Photo => request.ChoiceNumber is null && request.TrueFalse is null,
                _ => false,
            };
            if (!fits)
                return ExamErrors.AnswerDoesNotFit;
            if (request.PhotoId is not null && !await _database.AnswerPhotos.AnyAsync(p => p.Id == request.PhotoId && p.StudentId == me.Value.Id))
                return ExamErrors.ImageNotFound;

            item.ChoiceNumber = request.ChoiceNumber;
            item.TrueFalse = request.TrueFalse;
            item.Text = string.IsNullOrWhiteSpace(request.Text) ? null : request.Text.Trim();
            item.PhotoId = request.PhotoId;
            await _database.SaveChangesAsync();
            return await SessionAsync(attemptId);
        }

        public async Task<Result<ExamSessionDto>> SubmitAsync(int attemptId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var open = await OpenAttemptAsync(attemptId, me.Value);
            if (open.IsFailure)
                return open.Errors[0];

            var attempt = await _database.ExamAttempts
                .Include(a => a.Questions).ThenInclude(q => q.Question).ThenInclude(q => q.Choices)
                .FirstAsync(a => a.Id == attemptId);
            ExamGrading.HandIn(attempt, UtcNow(), timedOut: false);
            await _database.SaveChangesAsync();
            return await SessionAsync(attemptId);
        }

        // E10: the student left the exam page (another tab or app) or came back.
        public async Task<Result> RecordPageEventAsync(int attemptId, bool left)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var attempt = await _database.ExamAttempts.FirstOrDefaultAsync(a => a.Id == attemptId && a.StudentId == me.Value.Id);
            if (attempt is null)
                return ExamErrors.AttemptNotFound;
            // After the hand-in nothing is recorded any more.
            if (attempt.Status != SubmissionStatus.InProgress || attempt.DeadlineAt <= UtcNow())
                return Result.Ok();

            _database.ExamPageEvents.Add(new ExamPageEvent { AttemptId = attemptId, At = UtcNow(), Left = left });
            if (left)
                attempt.LeftPageCount++;
            await _database.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<Result<QuestionImageFile>> GetQuestionImageAsync(int attemptId, int imageId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var belongs = await _database.ExamAttemptQuestions.AnyAsync(q => q.AttemptId == attemptId && q.Attempt.StudentId == me.Value.Id && q.Question.ImageId == imageId);
            if (!belongs)
                return ExamErrors.ImageNotFound;
            return await new QuestionBankService(_database).GetImageAsync(imageId);
        }

        // E2: the PDF of the student's own attempt.
        public async Task<Result<ExamPaperFile>> GetPaperAsync(int attemptId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var paper = await _database.ExamAttempts.AsNoTracking()
                .Where(a => a.Id == attemptId && a.StudentId == me.Value.Id && a.Exam.Paper != null)
                .Select(a => new ExamPaperFile { FileName = a.Exam.Paper!.FileName, Data = a.Exam.Paper.Data })
                .FirstOrDefaultAsync();
            if (paper is null)
                return ExamErrors.PaperNotFound;
            return paper;
        }

        // E17: shown to the students of the exam once it has ended.
        public async Task<Result<List<HonourEntryDto>>> HonourBoardAsync(int examId)
        {
            var me = await FindMeAsync();
            if (me.IsFailure)
                return me.Errors[0];
            var exam = await _database.Exams.AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == examId && (e.Groups.Any(g => g.GroupId == me.Value.GroupId) || e.Attempts.Any(a => a.StudentId == me.Value.Id)));
            if (exam is null)
                return ExamErrors.ExamNotForYou;
            if (UtcNow() < exam.EndsAt)
                return new List<HonourEntryDto>();
            return await ExamGrading.HonourBoardAsync(_database, examId);
        }

        // ---------- Helpers ----------

        private async Task<Result<ExamAttempt>> OpenAttemptAsync(int attemptId, Student student)
        {
            var attempt = await _database.ExamAttempts.FirstOrDefaultAsync(a => a.Id == attemptId && a.StudentId == student.Id);
            if (attempt is null)
                return ExamErrors.AttemptNotFound;
            if (attempt.Status != SubmissionStatus.InProgress)
                return attempt.TimedOut ? ExamErrors.ExamTimeOver : ExamErrors.AlreadySubmitted;
            if (attempt.DeadlineAt <= UtcNow())
            {
                await ExamGrading.FinishExpiredAsync(_database, UtcNow(), attempt.ExamId, student.Id);
                return ExamErrors.ExamTimeOver;
            }
            return attempt;
        }

        private async Task<ExamSessionDto> SessionAsync(int attemptId)
        {
            var attempt = await _database.ExamAttempts.AsNoTracking().Include(a => a.Exam).FirstAsync(a => a.Id == attemptId);
            var items = await _database.ExamAttemptQuestions.AsNoTracking()
                .Where(q => q.AttemptId == attemptId)
                .OrderBy(q => q.SortOrder)
                .Select(q => new
                {
                    q.Id,
                    q.QuestionId,
                    q.Points,
                    q.ChoiceOrder,
                    q.Question.Type,
                    q.Question.Text,
                    q.Question.ImageId,
                    q.Question.CorrectAnswer,
                    q.Question.ModelAnswer,
                    Choices = q.Question.Choices.OrderBy(c => c.SortOrder).Select(c => new { c.Text, c.IsCorrect }).ToList(),
                    q.ChoiceNumber,
                    q.TrueFalse,
                    AnswerText = q.Text,
                    q.PhotoId,
                    q.AwardedPoints,
                })
                .ToListAsync();

            var now = UtcNow();
            var approved = attempt.Status == SubmissionStatus.Approved;
            var canAnswer = attempt.Status == SubmissionStatus.InProgress && attempt.DeadlineAt > now;
            return new ExamSessionDto
            {
                AttemptId = attempt.Id,
                ExamId = attempt.ExamId,
                Title = attempt.Exam.Title,
                AttemptNumber = attempt.AttemptNumber,
                MaxAttempts = attempt.Exam.MaxAttempts,
                State = attempt.Status switch
                {
                    SubmissionStatus.Approved => StudentHomeworkState.Approved,
                    SubmissionStatus.Submitted => StudentHomeworkState.Submitted,
                    _ => canAnswer ? StudentHomeworkState.Open : StudentHomeworkState.Submitted,
                },
                CanAnswer = canAnswer,
                DeadlineAt = attempt.DeadlineAt,
                ServerNow = now,
                Score = approved ? attempt.Score : null,
                MaxScore = attempt.MaxScore,
                HasPaper = attempt.Exam.PaperId != null,
                Questions = items.Select(q =>
                {
                    // Choices in the order fixed for this student, each with its number in the bank.
                    var numbered = q.Choices.Select((c, index) => (Number: index + 1, c.Text, c.IsCorrect)).ToList();
                    var shown = string.IsNullOrEmpty(q.ChoiceOrder)
                        ? numbered
                        : q.ChoiceOrder.Split(',').Select(int.Parse).Where(n => n >= 1 && n <= numbered.Count).Select(n => numbered[n - 1]).ToList();
                    return new ExamSessionQuestionDto
                    {
                        QuestionId = q.QuestionId,
                        AnswerId = q.Id,
                        Type = (QuestionKind)q.Type,
                        Text = q.Text,
                        ImageId = q.ImageId,
                        Points = q.Points,
                        Choices = shown.Select(c => new ExamChoiceDto { Number = c.Number, Text = c.Text }).ToList(),
                        ChoiceNumber = q.ChoiceNumber,
                        TrueFalse = q.TrueFalse,
                        AnswerText = q.AnswerText,
                        PhotoId = q.PhotoId,
                        CorrectChoiceNumber = approved && q.Type == QuestionType.MultipleChoice ? numbered.FirstOrDefault(c => c.IsCorrect).Number : null,
                        CorrectAnswer = approved ? q.CorrectAnswer : null,
                        ModelAnswer = approved ? q.ModelAnswer : null,
                        AwardedPoints = approved ? q.AwardedPoints : null,
                    };
                }).ToList(),
            };
        }

        private async Task<Result<Student>> FindMeAsync()
        {
            var userId = _currentUser.TenantUserId;
            var student = await _database.Students.Include(s => s.User).FirstOrDefaultAsync(s => s.UserId == userId);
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
    }
}
