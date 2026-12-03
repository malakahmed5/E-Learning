namespace ELearningHub.Core.Entities
{
    public enum SupportTarget
    {
        // Lesson and grade problems: the teacher and the assistants answer.
        Teacher = 1,
        // Platform and code problems: the platform owner answers.
        Owner = 2,
    }

    // Module 11 (docs/16: O3, O9-O12): a problem sent by a student or a teacher.
    public class SupportTicket : HubEntity
    {
        public int TenantId { get; set; }
        public Tenant Tenant { get; set; } = default!;

        public int OpenedByAccountId { get; set; }
        public Account OpenedByAccount { get; set; } = default!;
        public MembershipRole OpenedByRole { get; set; }

        public SupportTarget Target { get; set; }
        public string Subject { get; set; } = default!;
        public bool IsClosed { get; set; }
        public DateTime LastMessageAt { get; set; }

        // Something new to read, for the person who asked and for the side that answers.
        public bool OpenerUnread { get; set; }
        public bool AnswererUnread { get; set; }

        public ICollection<SupportMessage> Messages { get; set; } = [];
    }

    public class SupportMessage : HubEntity
    {
        public int TicketId { get; set; }
        public SupportTicket Ticket { get; set; } = default!;
        public int AuthorAccountId { get; set; }
        public Account AuthorAccount { get; set; } = default!;
        public bool FromOpener { get; set; }
        public string Text { get; set; } = default!;
    }
}
