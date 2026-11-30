using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Admin
{
    // The teacher's public profile, as the teacher edits it.
    public class TeacherProfileDto
    {
        public string Slug { get; set; } = default!;
        public string DisplayName { get; set; } = default!;
        public string? Subject { get; set; }
        public string? Bio { get; set; }
        public string? LogoUrl { get; set; }
        public string? PhotoUrl { get; set; }
        public string? CustomDomain { get; set; }
    }

    public class SaveTeacherProfileRequest
    {
        [MaxLength(100)]
        public string? Subject { get; set; }

        [MaxLength(1000)]
        public string? Bio { get; set; }
    }

    // A picture as stored (logo or photo).
    public class TeacherImageFile
    {
        public string ContentType { get; set; } = default!;
        public byte[] Data { get; set; } = [];
    }

    // The owner sets the teacher's own domain. Empty removes it.
    public class SetCustomDomainRequest
    {
        [MaxLength(253), RegularExpression(@"^([a-zA-Z0-9]([a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z]{2,}$", ErrorMessage = "Not a valid domain name.")]
        public string? CustomDomain { get; set; }
    }
}
