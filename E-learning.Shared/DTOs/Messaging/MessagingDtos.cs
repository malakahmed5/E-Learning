using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Messaging
{
    // Module 8 (docs/15): WhatsApp packages, the teacher's WhatsApp settings and the message log.

    public class MessagePlanDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public decimal Price { get; set; }
        public int MessagesPerMonth { get; set; }
        public bool IsActive { get; set; }
        public int ActiveTeachers { get; set; }
    }

    public class SaveMessagePlanRequest
    {
        [Required, MinLength(2), MaxLength(80)]
        public string Name { get; set; } = default!;

        [Range(0, 1_000_000)]
        public decimal Price { get; set; }

        [Range(0, 1_000_000)]
        public int MessagesPerMonth { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class ActivateMessagePlanRequest
    {
        [Range(1, int.MaxValue)]
        public int PlanId { get; set; }

        [MaxLength(200)]
        public string? Note { get; set; }
    }

    public class MessagePeriodDto
    {
        public int Id { get; set; }
        public string PlanName { get; set; } = default!;
        public decimal Price { get; set; }
        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }
        public int MessagesLimit { get; set; }
        public int MessagesUsed { get; set; }
        public string Source { get; set; } = default!;
        public string? Note { get; set; }
    }

    public class MessageTeacherDto
    {
        public int TenantId { get; set; }
        public string DisplayName { get; set; } = default!;
        public string Slug { get; set; } = default!;
        public MessagePeriodDto? Current { get; set; }
    }

    public class WhatsAppSettingsDto
    {
        // W2: the teacher's own WhatsApp number (Egyptian mobile). Empty = not connected yet.
        [RegularExpression("^01[0125][0-9]{8}$")]
        public string? Number { get; set; }

        // W7: each kind on or off.
        public bool SendAbsence { get; set; } = true;
        public bool SendMissedHomework { get; set; } = true;
        public bool SendExamGrade { get; set; } = true;
        public bool SendMonthlyReport { get; set; } = true;

        // W8: the day the teacher's month ends (1–28), or 0 for the last day of the month.
        [Range(0, 28)]
        public int ReportDay { get; set; }
    }

    public class WhatsAppStatusDto
    {
        public MessagePeriodDto? Current { get; set; }
        public WhatsAppSettingsDto Settings { get; set; } = new();
        // W5: messages not sent this month because the package was used up or missing.
        public int NotSentThisMonth { get; set; }
        public int SentThisMonth { get; set; }
    }

    public class ParentMessageDto
    {
        public int Id { get; set; }
        public DateTime At { get; set; }
        public string StudentName { get; set; } = default!;
        // "Absence", "MissedHomework", "ExamGrade", "MonthlyReport".
        public string Kind { get; set; } = default!;
        // "Sent", "Failed", "NoPackage", "NoNumber".
        public string Status { get; set; } = default!;
        public string ToNumber { get; set; } = default!;
        public string Text { get; set; } = default!;
    }
}
