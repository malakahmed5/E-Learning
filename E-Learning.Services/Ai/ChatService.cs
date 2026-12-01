using System.Text;
using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Settings;
using ELearning.Services.Abstraction;
using ELearning.Services.Exams;
using ELearning.Services.Tracking;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Ai;
using ELearning.Shared.Security;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ELearning.Services.Ai
{
    public static class ChatErrors
    {
        public static Error ThreadNotFound => Error.NotFound("Chat.ThreadNotFound", "This conversation was not found.");
        public static Error NoBooklet => Error.Conflict("Chat.NoBooklet", "The teacher has not uploaded a booklet for this chapter yet.");
        public static Error NotApprovedYet => Error.Conflict("Chat.NotApprovedYet", "You can ask about an answer after its result is approved.");
        public static Error AnswerNotYours => Error.NotFound("Chat.AnswerNotFound", "This answer was not found.");
        public static Error DailyLimit(int limit) => Error.Conflict("Chat.DailyLimit", $"You sent {limit} messages today, the daily limit. Come back tomorrow.");
        public static Error WrongKind => Error.Validation("Chat.WrongKind", "This kind of conversation is not available here.");
        public static Error TooLong => Error.Validation("Chat.TooLong", "The conversation is too long. Start a new one.");
    }

    // Module 6 (docs/13: A11–A15): the chatbot. Each AI answer takes one grading from the teacher's month (A12);
    // students have a daily limit the teacher sets (A13); it is always on (A14); and a student's conversations are
    // returned only to that student — no staff endpoint reads them (A15).
    public class ChatService : IChatService
    {
        public const int MaxMessagesPerThread = 60;
        // Only the last messages go to the AI with each question, to keep each answer cheap.
        private const int HistorySent = 12;

        private readonly IELearningDbContext _database;
        private readonly ICurrentUser _currentUser;
        private readonly AiQuotaService _quota;
        private readonly IAiProvider _ai;
        private readonly TimeProvider _clock;
        private readonly ILogger<ChatService> _logger;

        public ChatService(IELearningDbContext database, ICurrentUser currentUser, AiQuotaService quota, IAiProvider ai, TimeProvider clock, ILogger<ChatService> logger)
        {
            _database = database;
            _currentUser = currentUser;
            _quota = quota;
            _ai = ai;
            _clock = clock;
            _logger = logger;
        }

        private int UserId => _currentUser.TenantUserId!.Value;
        private bool IsStudent => _currentUser.Role == AppRoles.Student;

        // ---------- What the student or teacher sees ----------

        public async Task<Result<ChatHomeDto>> HomeAsync()
        {
            var home = new ChatHomeDto();
            if (IsStudent)
            {
                var student = await StudentAsync();
                if (student.IsFailure)
                    return student.Errors[0];
                home.DailyLimit = await DailyLimitAsync();
                home.UsedToday = await SentTodayAsync();
                // Only chapters of the student's year that have a booklet can be asked about.
                home.Chapters = await _database.ChapterMaterials.AsNoTracking()
                    .Where(m => m.Chapter.GradeLevel == student.Value.GradeLevel && !m.Chapter.IsArchived)
                    .OrderBy(m => m.Chapter.SortOrder)
                    .Select(m => new ChatChapterDto { ChapterId = m.ChapterId, Name = m.Chapter.Name })
                    .ToListAsync();
            }
            else
            {
                home.Chapters = await _database.Chapters.AsNoTracking().Where(c => !c.IsArchived)
                    .OrderBy(c => c.GradeLevel).ThenBy(c => c.SortOrder)
                    .Select(c => new ChatChapterDto { ChapterId = c.Id, Name = c.Name })
                    .ToListAsync();
            }

            home.Threads = await _database.ChatThreads.AsNoTracking()
                .Where(t => t.UserId == UserId)
                .OrderByDescending(t => t.UpdatedAt ?? t.CreatedAt)
                .Take(50)
                .Select(t => new ChatThreadSummaryDto { Id = t.Id, Kind = t.Kind.ToString(), Title = t.Title, LastAt = t.UpdatedAt ?? t.CreatedAt })
                .ToListAsync();
            return home;
        }

        public async Task<Result<ChatThreadDto>> GetAsync(int threadId)
        {
            var thread = await _database.ChatThreads.AsNoTracking().FirstOrDefaultAsync(t => t.Id == threadId && t.UserId == UserId);
            if (thread is null)
                return ChatErrors.ThreadNotFound;
            return await ToDtoAsync(thread);
        }

        // ---------- Starting a conversation ----------

        public async Task<Result<ChatThreadDto>> StartAsync(StartChatRequest request)
        {
            ChatThread thread;
            switch (request.Kind)
            {
                case "Lesson" when IsStudent:
                {
                    var student = await StudentAsync();
                    if (student.IsFailure)
                        return student.Errors[0];
                    var chapter = await _database.Chapters.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.ChapterId && c.GradeLevel == student.Value.GradeLevel && !c.IsArchived);
                    if (chapter is null)
                        return ExamErrors.ChapterNotFound;
                    if (!await _database.ChapterMaterials.AnyAsync(m => m.ChapterId == chapter.Id))
                        return ChatErrors.NoBooklet;
                    thread = new ChatThread { UserId = UserId, Kind = ChatKind.Lesson, ChapterId = chapter.Id, Title = chapter.Name };
                    break;
                }
                case "Mistake" when IsStudent:
                {
                    var student = await StudentAsync();
                    if (student.IsFailure)
                        return student.Errors[0];
                    var context = await MistakeAsync(student.Value.Id, request.HomeworkAnswerId, request.ExamAnswerId);
                    if (context.IsFailure)
                        return context.Errors[0];
                    thread = new ChatThread { UserId = UserId, Kind = ChatKind.Mistake, HomeworkAnswerId = request.HomeworkAnswerId, ExamAnswerId = request.ExamAnswerId, Title = context.Value.Title };
                    break;
                }
                case "TeacherHelper" when !IsStudent:
                {
                    string title = "مساعد المدرس";
                    if (request.ChapterId is not null)
                    {
                        var name = await _database.Chapters.Where(c => c.Id == request.ChapterId).Select(c => c.Name).FirstOrDefaultAsync();
                        if (name is null)
                            return ExamErrors.ChapterNotFound;
                        title = name;
                    }
                    thread = new ChatThread { UserId = UserId, Kind = ChatKind.TeacherHelper, ChapterId = request.ChapterId, Title = title };
                    break;
                }
                default:
                    return ChatErrors.WrongKind;
            }

            _database.ChatThreads.Add(thread);
            await _database.SaveChangesAsync();
            return await ToDtoAsync(thread);
        }

        // ---------- Sending a message ----------

        public async Task<Result<ChatThreadDto>> SendAsync(int threadId, SendChatRequest request)
        {
            var thread = await _database.ChatThreads.FirstOrDefaultAsync(t => t.Id == threadId && t.UserId == UserId);
            if (thread is null)
                return ChatErrors.ThreadNotFound;

            string instructions;
            byte[]? pdf = null;
            string? pdfName = null;
            if (IsStudent)
            {
                var student = await StudentAsync();
                if (student.IsFailure)
                    return student.Errors[0];
                var limit = await DailyLimitAsync();
                if (await SentTodayAsync() >= limit)
                    return ChatErrors.DailyLimit(limit);
            }

            var history = await _database.ChatMessages.AsNoTracking().Where(m => m.ThreadId == threadId).OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                .Select(m => new { m.FromUser, m.Text }).ToListAsync();
            if (history.Count >= MaxMessagesPerThread)
                return ChatErrors.TooLong;

            switch (thread.Kind)
            {
                case ChatKind.Lesson:
                {
                    var material = await _database.ChapterMaterials.AsNoTracking().Where(m => m.ChapterId == thread.ChapterId).Select(m => new { m.FileName, m.Data }).FirstOrDefaultAsync();
                    if (material is null)
                        return ChatErrors.NoBooklet;
                    pdf = material.Data;
                    pdfName = material.FileName;
                    instructions = "You are a patient tutor for a school student. Answer ONLY from the attached teacher's booklet. " +
                                   "If the answer is not in the booklet, say so kindly and suggest asking the teacher. Explain step by step, simply, in Egyptian Arabic. " +
                                   "Never write full answers to graded homework; guide the student to solve it.";
                    break;
                }
                case ChatKind.Mistake:
                {
                    var student = await StudentAsync();
                    if (student.IsFailure)
                        return student.Errors[0];
                    var context = await MistakeAsync(student.Value.Id, thread.HomeworkAnswerId, thread.ExamAnswerId);
                    if (context.IsFailure)
                        return context.Errors[0];
                    instructions = "You are a patient tutor. The student asks why their answer was wrong. Explain the mistake and the right way, simply, in Egyptian Arabic.\n" + context.Value.Facts;
                    break;
                }
                default:
                {
                    instructions = "You help the teacher write questions, model answers and explanations for their students. Answer in the teacher's language.";
                    if (thread.ChapterId is not null)
                    {
                        var material = await _database.ChapterMaterials.AsNoTracking().Where(m => m.ChapterId == thread.ChapterId).Select(m => new { m.FileName, m.Data }).FirstOrDefaultAsync();
                        if (material is not null)
                        {
                            pdf = material.Data;
                            pdfName = material.FileName;
                            instructions += " Use the attached booklet of the chapter.";
                        }
                    }
                    break;
                }
            }

            // A12: one answer = one grading from the teacher's month. Taken before asking, given back if the AI fails.
            var taken = await _quota.TakeAsync(AiUsageKind.Chat, 1);
            if (taken.IsFailure)
                return taken.Errors[0];

            var text = request.Text.Trim();
            var messages = history.TakeLast(HistorySent).Select(m => (m.FromUser, m.Text)).ToList();
            messages.Add((true, text));
            string answer;
            try
            {
                answer = await _ai.ChatAsync(new AiChatRequest { Instructions = instructions, Pdf = pdf, PdfName = pdfName, Messages = messages }, CancellationToken.None);
            }
            catch (AiUnavailableException exception)
            {
                _logger.LogWarning("AI chat failed: {Reason}", exception.Message);
                await _quota.GiveBackAsync(taken.Value, 1);
                return AiTeachingErrors.Unavailable;
            }

            var now = _clock.GetUtcNow().UtcDateTime;
            _database.ChatMessages.Add(new ChatMessage { ThreadId = threadId, FromUser = true, Text = text, CreatedAt = now });
            _database.ChatMessages.Add(new ChatMessage { ThreadId = threadId, FromUser = false, Text = answer.Length > 8000 ? answer[..8000] : answer.Trim(), CreatedAt = now.AddTicks(1) });
            thread.UpdatedAt = now;
            await _database.SaveChangesAsync();
            return await ToDtoAsync(thread);
        }

        // ---------- The teacher's setting (A13) ----------

        public async Task<ChatSettingsDto> GetSettingsAsync()
        {
            return new ChatSettingsDto { DailyLimit = await DailyLimitAsync() };
        }

        public async Task<Result<ChatSettingsDto>> SetSettingsAsync(ChatSettingsDto request)
        {
            var settings = await _database.TeacherSettings.FirstOrDefaultAsync(s => s.Id == TeacherSettings.SingleRowId);
            if (settings is null)
            {
                settings = new TeacherSettings { Id = TeacherSettings.SingleRowId };
                _database.TeacherSettings.Add(settings);
            }
            settings.ChatDailyLimit = request.DailyLimit;
            await _database.SaveChangesAsync();
            return new ChatSettingsDto { DailyLimit = settings.ChatDailyLimit };
        }

        // ---------- Helpers ----------

        private sealed record StudentInfo(int Id, Core.Entities.Groups.GradeLevel GradeLevel);
        private sealed record MistakeContext(string Title, string Facts);

        private async Task<Result<StudentInfo>> StudentAsync()
        {
            var student = await _database.Students.AsNoTracking()
                .Where(s => s.UserId == UserId)
                .Select(s => new { s.Id, s.Group.GradeLevel, s.AccessEndsAt })
                .FirstOrDefaultAsync();
            if (student is null)
                return ExamErrors.NotAStudent;
            if (student.AccessEndsAt is null || student.AccessEndsAt <= _clock.GetUtcNow().UtcDateTime)
                return ExamErrors.SubscriptionNeeded;
            return new StudentInfo(student.Id, student.GradeLevel);
        }

        private async Task<int> DailyLimitAsync()
        {
            return await _database.TeacherSettings.Where(s => s.Id == TeacherSettings.SingleRowId).Select(s => (int?)s.ChatDailyLimit).FirstOrDefaultAsync()
                   ?? TeacherSettings.DefaultChatDailyLimit;
        }

        // Messages this user sent since midnight in Egypt.
        private async Task<int> SentTodayAsync()
        {
            var today = LessonCalendar.EgyptToday(_clock);
            var since = LessonCalendar.EgyptToUtc(today.ToDateTime(TimeOnly.MinValue));
            return await _database.ChatMessages.CountAsync(m => m.FromUser && m.Thread.UserId == UserId && m.CreatedAt >= since);
        }

        // Only the student's own answers, and only after approval (the right answer is shown then).
        private async Task<Result<MistakeContext>> MistakeAsync(int studentId, int? homeworkAnswerId, int? examAnswerId)
        {
            if ((homeworkAnswerId is null) == (examAnswerId is null))
                return ChatErrors.AnswerNotYours;

            var facts = new StringBuilder();
            if (homeworkAnswerId is not null)
            {
                var answer = await _database.HomeworkAnswers.AsNoTracking()
                    .Include(a => a.Question).ThenInclude(q => q.Choices)
                    .Include(a => a.Submission)
                    .FirstOrDefaultAsync(a => a.Id == homeworkAnswerId && a.Submission.StudentId == studentId);
                if (answer is null)
                    return ChatErrors.AnswerNotYours;
                if (answer.Submission.Status != SubmissionStatus.Approved)
                    return ChatErrors.NotApprovedYet;
                Describe(facts, answer.Question, answer.ChoiceNumber, answer.TrueFalse, answer.Text, answer.AwardedPoints);
                return new MistakeContext(Shorten(answer.Question.Text), facts.ToString());
            }

            var examAnswer = await _database.ExamAttemptQuestions.AsNoTracking()
                .Include(a => a.Question).ThenInclude(q => q.Choices)
                .Include(a => a.Attempt)
                .FirstOrDefaultAsync(a => a.Id == examAnswerId && a.Attempt.StudentId == studentId);
            if (examAnswer is null)
                return ChatErrors.AnswerNotYours;
            if (examAnswer.Attempt.Status != SubmissionStatus.Approved)
                return ChatErrors.NotApprovedYet;
            Describe(facts, examAnswer.Question, examAnswer.ChoiceNumber, examAnswer.TrueFalse, examAnswer.Text, examAnswer.AwardedPoints);
            return new MistakeContext(Shorten(examAnswer.Question.Text), facts.ToString());
        }

        private static void Describe(StringBuilder facts, Question question, int? choice, bool? trueFalse, string? text, decimal? points)
        {
            facts.AppendLine("Question: " + question.Text);
            var choices = question.Choices.OrderBy(c => c.SortOrder).ToList();
            for (var index = 0; index < choices.Count; index++)
                facts.AppendLine($"Choice {index + 1}: {choices[index].Text}{(choices[index].IsCorrect ? " (right)" : "")}");
            if (question.CorrectAnswer is not null)
                facts.AppendLine("Right answer: " + (question.CorrectAnswer.Value ? "true" : "false"));
            if (!string.IsNullOrWhiteSpace(question.ModelAnswer))
                facts.AppendLine("Model answer: " + question.ModelAnswer);
            facts.AppendLine("Student's answer: " + (choice is not null ? $"choice {choice}" : trueFalse is not null ? (trueFalse.Value ? "true" : "false") : text ?? "(a photo or nothing)"));
            facts.AppendLine($"Marks given: {points} of {question.Points}");
        }

        private static string Shorten(string text)
        {
            var single = text.Replace('\n', ' ').Trim();
            return single.Length <= 80 ? single : single[..80] + "…";
        }

        private async Task<ChatThreadDto> ToDtoAsync(ChatThread thread)
        {
            var messages = await _database.ChatMessages.AsNoTracking()
                .Where(m => m.ThreadId == thread.Id)
                .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                .Select(m => new ChatMessageDto { FromUser = m.FromUser, Text = m.Text, At = m.CreatedAt })
                .ToListAsync();
            return new ChatThreadDto { Id = thread.Id, Kind = thread.Kind.ToString(), Title = thread.Title, ChapterId = thread.ChapterId, Messages = messages };
        }
    }
}
