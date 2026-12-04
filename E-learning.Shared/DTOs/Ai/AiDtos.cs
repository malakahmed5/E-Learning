using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Ai
{
    // Module 6 (docs/13): AI packages, their use, and who used how much.

    public class AiPlanDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public decimal Price { get; set; }
        public int QuestionsPerMonth { get; set; }
        public int GradingsPerMonth { get; set; }
        public bool IsActive { get; set; }
        // How many teachers have this package this month.
        public int ActiveTeachers { get; set; }
    }

    public class SaveAiPlanRequest
    {
        [Required, MinLength(2), MaxLength(80)]
        public string Name { get; set; } = default!;

        [Range(0, 1_000_000)]
        public decimal Price { get; set; }

        [Range(0, 1_000_000)]
        public int QuestionsPerMonth { get; set; }

        [Range(0, 1_000_000)]
        public int GradingsPerMonth { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class ActivateAiPlanRequest
    {
        [Range(1, int.MaxValue)]
        public int PlanId { get; set; }

        [MaxLength(200)]
        public string? Note { get; set; }
    }

    public class AiPeriodDto
    {
        public int Id { get; set; }
        public string PlanName { get; set; } = default!;
        public decimal Price { get; set; }
        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }
        public int QuestionsLimit { get; set; }
        public int QuestionsUsed { get; set; }
        public int GradingsLimit { get; set; }
        public int GradingsUsed { get; set; }
        // "Owner" (trial or gift) or "Paymob".
        public string Source { get; set; } = default!;
        public string? Note { get; set; }
    }

    // The owner's list: every teacher with this month's package (or none).
    public class AiTeacherDto
    {
        public int TenantId { get; set; }
        public string DisplayName { get; set; } = default!;
        public string Slug { get; set; } = default!;
        public AiPeriodDto? Current { get; set; }
    }

    public class AiPersonUsageDto
    {
        public int AccountId { get; set; }
        public string FullName { get; set; } = default!;
        public int Questions { get; set; }
        public int Gradings { get; set; }
        // A15: all students' chatbot answers together, as one line, with no names.
        public bool IsStudents { get; set; }
    }

    public class ChapterMaterialDto
    {
        public int ChapterId { get; set; }
        public string FileName { get; set; } = default!;
        public int SizeBytes { get; set; }
        public DateTime UploadedAt { get; set; }
    }

    public class GenerateQuestionsRequest
    {
        [Range(1, int.MaxValue)]
        public int ChapterId { get; set; }

        public int? TopicId { get; set; }

        [Range(1, 20)]
        public int Count { get; set; } = 5;

        // Null = a mix of multiple choice, true/false and written.
        [EnumDataType(typeof(ELearning.Shared.DTOs.Exams.QuestionKind))]
        public ELearning.Shared.DTOs.Exams.QuestionKind? Type { get; set; }

        [EnumDataType(typeof(ELearning.Shared.DTOs.Exams.Difficulty))]
        public ELearning.Shared.DTOs.Exams.Difficulty Difficulty { get; set; } = ELearning.Shared.DTOs.Exams.Difficulty.Medium;

        // Optional wishes ("about the experiment of page 12").
        [MaxLength(500)]
        public string? Notes { get; set; }
    }

    public class AiSuggestionDto
    {
        public int AnswerId { get; set; }
        public decimal Points { get; set; }
        public int MaxPoints { get; set; }
        public string Reason { get; set; } = default!;
    }

    // ---------- Chatbot (A11–A15) ----------

    public class ChatChapterDto
    {
        public int ChapterId { get; set; }
        public string Name { get; set; } = default!;
    }

    public class ChatThreadSummaryDto
    {
        public int Id { get; set; }
        // "Lesson", "Mistake" or "TeacherHelper".
        public string Kind { get; set; } = default!;
        public string Title { get; set; } = default!;
        public DateTime LastAt { get; set; }
    }

    public class ChatMessageDto
    {
        public bool FromUser { get; set; }
        public string Text { get; set; } = default!;
        public DateTime At { get; set; }
    }

    public class ChatThreadDto
    {
        public int Id { get; set; }
        public string Kind { get; set; } = default!;
        public string Title { get; set; } = default!;
        public int? ChapterId { get; set; }
        public List<ChatMessageDto> Messages { get; set; } = [];
    }

    public class ChatHomeDto
    {
        // Students: the daily limit and how many were sent today (A13). Zero for staff.
        public int DailyLimit { get; set; }
        public int UsedToday { get; set; }
        // Students: chapters of their year that have a booklet. Staff: all chapters.
        public List<ChatChapterDto> Chapters { get; set; } = [];
        public List<ChatThreadSummaryDto> Threads { get; set; } = [];
    }

    public class StartChatRequest
    {
        [Required, RegularExpression("^(Lesson|Mistake|TeacherHelper)$")]
        public string Kind { get; set; } = default!;
        public int? ChapterId { get; set; }
        public int? HomeworkAnswerId { get; set; }
        public int? ExamAnswerId { get; set; }
    }

    public class SendChatRequest
    {
        [Required, MinLength(1), MaxLength(2000)]
        public string Text { get; set; } = default!;
    }

    public class ChatSettingsDto
    {
        [Range(1, 500)]
        public int DailyLimit { get; set; }
    }

    // What the teacher (and assistants with the Exams permission) see.
    public class AiStatusDto
    {
        public AiPeriodDto? Current { get; set; }
        // Teacher only: who used how much this month (A8). Empty for assistants.
        public List<AiPersonUsageDto> People { get; set; } = [];
    }
}
