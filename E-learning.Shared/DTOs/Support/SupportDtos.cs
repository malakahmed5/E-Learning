using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Support
{
    public class SupportTicketDto
    {
        public int Id { get; set; }
        public string Subject { get; set; } = default!;
        // "Teacher" or "Owner": who answers.
        public string Target { get; set; } = default!;
        public bool IsClosed { get; set; }
        public bool Unread { get; set; }
        public DateTime LastMessageAt { get; set; }
        public string OpenedByName { get; set; } = default!;
        public string OpenedByRole { get; set; } = default!;
        public string TenantName { get; set; } = default!;
    }

    public class SupportThreadDto : SupportTicketDto
    {
        // True for the person who sent the problem; the other side may close it.
        public bool IsMine { get; set; }
        public List<SupportMessageDto> Messages { get; set; } = [];
    }

    public class SupportMessageDto
    {
        public int Id { get; set; }
        public string AuthorName { get; set; } = default!;
        public bool FromOpener { get; set; }
        public string Text { get; set; } = default!;
        public DateTime At { get; set; }
    }

    public class SupportUnreadDto
    {
        public int Count { get; set; }
    }

    public class OpenSupportTicketRequest
    {
        [Required, RegularExpression("^(Teacher|Owner)$")]
        public string Target { get; set; } = default!;

        [Required, MinLength(3), MaxLength(150)]
        public string Subject { get; set; } = default!;

        [Required, MinLength(3), MaxLength(2000)]
        public string Text { get; set; } = default!;
    }

    public class SendSupportMessageRequest
    {
        [Required, MinLength(1), MaxLength(2000)]
        public string Text { get; set; } = default!;
    }
}
