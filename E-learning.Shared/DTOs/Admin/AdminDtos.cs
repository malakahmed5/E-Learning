using ELearning.Shared.Validation;
using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Admin
{
    public class CreateTenantRequest
    {
        // The name in the teacher's link. Small English letters, digits and dashes only.
        [Required, RegularExpression(@"^[a-z0-9]([a-z0-9-]{1,48})[a-z0-9]$",
            ErrorMessage = "Slug must be 3 to 50 characters: small English letters, digits and dashes.")]
        public string Slug { get; set; } = default!;

        // The teacher's name as students see it.
        [Required, MinLength(2), MaxLength(150)]
        public string DisplayName { get; set; } = default!;

        [Required, MinLength(2), MaxLength(150)]
        public string TeacherFullName { get; set; } = default!;

        [Required, EgyptianPhoneNumber]
        public string TeacherPhoneNumber { get; set; } = default!;

        // Every login code is emailed here.
        [Required, EmailAddress, MaxLength(254)]
        public string TeacherEmail { get; set; } = default!;

        // The teacher logs in with this username and this first password, and must change the password at the first login.
        [Required, Username]
        public string TeacherUsername { get; set; } = default!;

        [Required, MinLength(8), MaxLength(100)]
        public string TeacherPassword { get; set; } = default!;
    }

    // The owner or the teacher sets a new first password for someone; it must be changed at the next login.
    public class ResetPasswordRequest
    {
        [Required, MinLength(8), MaxLength(100)]
        public string NewPassword { get; set; } = default!;
    }

    public class TenantDto
    {
        public int Id { get; set; }
        public string Slug { get; set; } = default!;
        public string DisplayName { get; set; } = default!;
        public string? LogoUrl { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? TeacherFullName { get; set; }
        public string? TeacherPhoneNumber { get; set; }
        public string? TeacherEmail { get; set; }
        public string? TeacherUsername { get; set; }
        public string? CustomDomain { get; set; }
    }

    public class CreateTenantResponse
    {
        public TenantDto Tenant { get; set; } = default!;

        // True when the phone already had an account with a password (for example a teacher of a second subject).
        // That account keeps its own username and password; the ones in the request were not used.
        public bool ExistingAccount { get; set; }
    }


    public class SetTenantStatusRequest
    {
        public bool IsActive { get; set; }
    }

    public class CreateAcademicTermRequest
    {
        [Required, MinLength(2), MaxLength(100)]
        public string Name { get; set; } = default!;

        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
    }

    public class AcademicTermDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
    }
}
