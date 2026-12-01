using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Exams
{
    public enum ExamTimingKind
    {
        FixedTime = 1,
        Window = 2,
    }

    // ---------- Staff: making an exam ----------

    public class ExamQuestionInput
    {
        public int QuestionId { get; set; }

        // Empty = the question's own marks from the bank.
        [Range(1, 100)]
        public int? Points { get; set; }
    }

    public class ExamRuleInput
    {
        public int ChapterId { get; set; }
        public int? TopicId { get; set; }

        [EnumDataType(typeof(Difficulty))]
        public Difficulty Difficulty { get; set; }

        [Range(1, 50)]
        public int Count { get; set; }

        [Range(1, 100)]
        public int PointsEach { get; set; } = 1;
    }

    // E2: one box of a PDF exam's answer sheet. The question itself is in the PDF.
    public class AnswerSheetItemInput
    {
        [EnumDataType(typeof(QuestionKind))]
        public QuestionKind Type { get; set; } = QuestionKind.MultipleChoice;

        // Multiple choice: how many choices (أ, ب, ج...) and which one is right (1 = أ).
        [Range(2, 6)]
        public int ChoiceCount { get; set; } = 4;

        [Range(1, 6)]
        public int? CorrectChoice { get; set; }

        // True/false: the right answer.
        public bool? CorrectAnswer { get; set; }

        // Written and photo answers: optional model answer for the grader.
        [MaxLength(4000)]
        public string? ModelAnswer { get; set; }

        [Range(1, 100)]
        public int Points { get; set; } = 1;
    }

    public class CreateExamRequest
    {
        [Required, MinLength(2), MaxLength(150)]
        public string Title { get; set; } = default!;

        [MinLength(1), MaxLength(20)]
        public List<int> GroupIds { get; set; } = [];

        [EnumDataType(typeof(ExamTimingKind))]
        public ExamTimingKind Timing { get; set; } = ExamTimingKind.Window;

        public DateTime StartsAt { get; set; }

        // Window only: the last moment to start or answer.
        public DateTime? EndsAt { get; set; }

        [Range(1, 600)]
        public int DurationMinutes { get; set; } = 60;

        [Range(1, 10)]
        public int MaxAttempts { get; set; } = 1;

        public bool ShuffleQuestions { get; set; } = true;
        public bool ShuffleChoices { get; set; } = true;

        // Either fixed questions, or rules (different questions per student), not both.
        [MaxLength(100)]
        public List<ExamQuestionInput> Questions { get; set; } = [];

        [MaxLength(20)]
        public List<ExamRuleInput> Rules { get; set; } = [];

        // Or a PDF (uploaded first to /api/exams/papers) with its answer sheet.
        public int? PaperId { get; set; }

        [MaxLength(100)]
        public List<AnswerSheetItemInput> AnswerSheet { get; set; } = [];
    }

    public enum ExamPhase
    {
        Upcoming = 1,
        Running = 2,
        Ended = 3,
    }

    public class ExamGroupDto
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = default!;
    }

    public class ExamDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = default!;
        public int GradeLevel { get; set; }
        public ExamTimingKind Timing { get; set; }
        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }
        public int DurationMinutes { get; set; }
        public int MaxAttempts { get; set; }
        public bool ShuffleQuestions { get; set; }
        public bool ShuffleChoices { get; set; }
        // True when every student gets their own questions (rules).
        public bool RandomQuestions { get; set; }
        // True for an exam written as a PDF with an answer sheet (E2).
        public bool HasPaper { get; set; }
        public int QuestionCount { get; set; }
        public int MaxScore { get; set; }
        public ExamPhase Phase { get; set; }
        public List<ExamGroupDto> Groups { get; set; } = [];
        public int Students { get; set; }
        public int Submitted { get; set; }
        public int Waiting { get; set; }
    }

    public class ExamResultRowDto
    {
        public int StudentId { get; set; }
        public string StudentName { get; set; } = default!;
        public string GroupName { get; set; } = default!;
        public StudentHomeworkState State { get; set; }
        // The attempt shown: the best approved one, else the latest.
        public int? AttemptId { get; set; }
        public int Attempts { get; set; }
        public decimal? Score { get; set; }
        public int MaxScore { get; set; }
        public int Ungraded { get; set; }
        public int LeftPageCount { get; set; }
        public bool TimedOut { get; set; }
    }

    public class ExamResultsDto
    {
        public ExamDto Exam { get; set; } = default!;
        public List<ExamResultRowDto> Rows { get; set; } = [];
    }

    public class AttemptReviewDto
    {
        public int AttemptId { get; set; }
        public int ExamId { get; set; }
        public string Title { get; set; } = default!;
        public string StudentName { get; set; } = default!;
        public int AttemptNumber { get; set; }
        public StudentHomeworkState State { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public bool TimedOut { get; set; }
        public decimal? Score { get; set; }
        public int MaxScore { get; set; }
        public int LeftPageCount { get; set; }
        // When the student left the page (E10).
        public List<DateTime> LeftAt { get; set; } = [];
        public List<AnswerReviewDto> Answers { get; set; } = [];
    }

    public class HonourEntryDto
    {
        public int Rank { get; set; }
        public string StudentName { get; set; } = default!;
        public decimal Score { get; set; }
        public int MaxScore { get; set; }
    }

    // ---------- Student ----------

    public class MyExamItemDto
    {
        public int ExamId { get; set; }
        public string Title { get; set; } = default!;
        public ExamTimingKind Timing { get; set; }
        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }
        public int DurationMinutes { get; set; }
        public int QuestionCount { get; set; }
        public int MaxScore { get; set; }
        public StudentHomeworkState State { get; set; }
        public int AttemptsUsed { get; set; }
        public int MaxAttempts { get; set; }
        public bool CanStart { get; set; }
        // An attempt that is running now (continue it).
        public int? OpenAttemptId { get; set; }
        // The latest finished attempt (to see its result once approved).
        public int? LastAttemptId { get; set; }
        // The best approved score.
        public decimal? BestScore { get; set; }
    }

    public class ExamChoiceDto
    {
        // The choice's number in the bank: what the student sends back, whatever order it is shown in.
        public int Number { get; set; }
        public string Text { get; set; } = default!;
    }

    public class ExamSessionQuestionDto
    {
        public int QuestionId { get; set; }
        // This student's answer row (to ask the chatbot about it after approval).
        public int AnswerId { get; set; }
        public QuestionKind Type { get; set; }
        public string Text { get; set; } = default!;
        public int? ImageId { get; set; }
        public int Points { get; set; }
        public List<ExamChoiceDto> Choices { get; set; } = [];

        public int? ChoiceNumber { get; set; }
        public bool? TrueFalse { get; set; }
        public string? AnswerText { get; set; }
        public int? PhotoId { get; set; }

        // Only after approval.
        public int? CorrectChoiceNumber { get; set; }
        public bool? CorrectAnswer { get; set; }
        public string? ModelAnswer { get; set; }
        public decimal? AwardedPoints { get; set; }
    }

    public class ExamSessionDto
    {
        public int AttemptId { get; set; }
        public int ExamId { get; set; }
        public string Title { get; set; } = default!;
        public int AttemptNumber { get; set; }
        public int MaxAttempts { get; set; }
        public StudentHomeworkState State { get; set; }
        public bool CanAnswer { get; set; }
        public DateTime DeadlineAt { get; set; }
        // The server's clock, so the countdown does not depend on a wrong phone clock.
        public DateTime ServerNow { get; set; }
        public decimal? Score { get; set; }
        public int MaxScore { get; set; }
        // The exam is a PDF: the page shows it above the answer sheet.
        public bool HasPaper { get; set; }
        public List<ExamSessionQuestionDto> Questions { get; set; } = [];
    }

    public class ExamPaperFile
    {
        public string FileName { get; set; } = default!;
        public byte[] Data { get; set; } = default!;
    }

    public class PageEventRequest
    {
        public bool Left { get; set; }
    }
}
