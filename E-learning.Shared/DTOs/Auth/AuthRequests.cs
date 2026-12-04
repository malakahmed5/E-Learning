using ELearning.Shared.Validation;
using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Auth
{
    public class LoginRequest
    {
        // The mobile number, the email, or the username (teachers, assistants, owner).
        [Required, MaxLength(254)]
        public string Login { get; set; } = default!;

        [Required, MaxLength(100)]
        public string Password { get; set; } = default!;

        // Sent by the student app. Students can use only one device.
        [MaxLength(100)]
        public string? DeviceId { get; set; }
    }

    public class ResendLoginCodeRequest
    {
        [Required]
        public string ChallengeToken { get; set; } = default!;
    }

    public class ForgotPasswordRequest
    {
        [Required, EgyptianPhoneNumber]
        public string PhoneNumber { get; set; } = default!;
    }

    public class TwoFactorVerifyRequest
    {
        [Required]
        public string ChallengeToken { get; set; } = default!;

        // The 6 digits from the email.
        [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "Code must be 6 digits.")]
        public string Code { get; set; } = default!;

        // Students: the same device id as in the login step.
        [MaxLength(100)]
        public string? DeviceId { get; set; }
    }

    public class RefreshRequest
    {
        [Required]
        public string RefreshToken { get; set; } = default!;

        // The teacher the user wants to work with. Send it to choose or switch teacher.
        public int? TenantId { get; set; }

        [MaxLength(100)]
        public string? DeviceId { get; set; }
    }

    public class LogoutRequest
    {
        [Required]
        public string RefreshToken { get; set; } = default!;
    }

    public class AcceptInviteRequest
    {
        [Required, EgyptianPhoneNumber]
        public string PhoneNumber { get; set; } = default!;

        [Required, MaxLength(20)]
        public string InviteCode { get; set; } = default!;

        [Required, MinLength(8), MaxLength(100)]
        public string Password { get; set; } = default!;
    }

    // A logged-in person changes their own password (required at the first login when someone else set it).
    public class ChangePasswordRequest
    {
        [Required, MaxLength(100)]
        public string CurrentPassword { get; set; } = default!;

        [Required, MinLength(8), MaxLength(100)]
        public string NewPassword { get; set; } = default!;
    }
}
