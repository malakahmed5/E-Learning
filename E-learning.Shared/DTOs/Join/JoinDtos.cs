using ELearning.Shared.Validation;
using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Join
{
    // ---------- Public (the teacher's link, no login) ----------

    // A group a new student can ask for: name, grade and lesson times only.
    public class PublicGroupDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public int GradeLevel { get; set; }
        public string? CenterName { get; set; }
        public List<string> LessonTimes { get; set; } = [];
    }

    public class JoinRequestForm
    {
        [Required, MinLength(2), MaxLength(150)]
        public string FullName { get; set; } = default!;

        [Required, EgyptianPhoneNumber]
        public string PhoneNumber { get; set; } = default!;

        [Required, EmailAddress, MaxLength(254)]
        public string Email { get; set; } = default!;

        [Required, MinLength(2), MaxLength(150)]
        public string ParentName { get; set; } = default!;

        [Required, EgyptianPhoneNumber]
        public string ParentWhatsApp { get; set; } = default!;

        public bool ParentConsent { get; set; }

        [Range(1, 6)]
        public int GradeLevel { get; set; }

        public int? PreferredGroupId { get; set; }
    }

    // ---------- Staff ----------

    public class JoinRequestDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = default!;
        public string PhoneNumber { get; set; } = default!;
        public string Email { get; set; } = default!;
        public string ParentName { get; set; } = default!;

        // Hidden digits for assistants, like on the students page.
        public string ParentWhatsApp { get; set; } = default!;

        public bool ParentConsent { get; set; }
        public int GradeLevel { get; set; }
        public int? PreferredGroupId { get; set; }
        public string? PreferredGroupName { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ApproveJoinRequest
    {
        [Range(1, int.MaxValue)]
        public int GroupId { get; set; }
    }
}
