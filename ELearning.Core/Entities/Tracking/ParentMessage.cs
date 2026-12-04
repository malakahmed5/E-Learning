using ELearning.Core.Entities.Students;

namespace ELearning.Core.Entities.Tracking
{
    // Module 8 (docs/15: W6): the kinds of WhatsApp messages to parents.
    public enum ParentMessageKind
    {
        Absence = 1,
        MissedHomework = 2,
        ExamGrade = 3,
        MonthlyReport = 4,
    }

    public enum ParentMessageStatus
    {
        Sent = 1,
        // The sending service refused it (wrong number, service down...).
        Failed = 2,
        // W5: the WhatsApp package was used up (or there was none): not sent, the teacher is told.
        NoPackage = 3,
        // The teacher has not connected a WhatsApp number yet.
        NoNumber = 4,
    }

    // Every message to a parent, sent or not. The teacher sees this list.
    public class ParentMessage : BaseEntity<int>
    {
        public int StudentId { get; set; }
        public Student Student { get; set; } = default!;

        public ParentMessageKind Kind { get; set; }
        public ParentMessageStatus Status { get; set; }

        public string ToNumber { get; set; } = default!;
        public string Text { get; set; } = default!;
        public string? Error { get; set; }

        // One message per event: "absence:12:2026-12-01", "homework:40", "exam:7", "report:2026-12-25".
        // A unique index keeps the same event from being sent twice.
        public string EventKey { get; set; } = default!;
    }
}
