namespace ELearning.Shared.DTOs.Auth
{
    public enum LoginStatus
    {
        // Login is finished. The session is in the response.
        Authenticated,

        // Password was correct. A 6-digit code was emailed; send it to the verify endpoint.
        TwoFactorRequired,
    }

    public class LoginResponse
    {
        public LoginStatus Status { get; set; }

        // Short-lived token that proves the password step passed. Only for the two-factor endpoints.
        public string? ChallengeToken { get; set; }

        // Where the login code went, with hidden letters: "mo***@gmail.com".
        public string? CodeSentTo { get; set; }

        public SessionDto? Session { get; set; }
    }

    public class SessionDto
    {
        public string AccessToken { get; set; } = default!;
        public DateTime AccessTokenExpiresAt { get; set; }
        public string RefreshToken { get; set; } = default!;

        public AccountDto Account { get; set; } = default!;

        // The teachers this account belongs to. Shown to the user to choose from.
        public List<MembershipDto> Memberships { get; set; } = [];

        // The teacher this session works with. Null when the user still has to choose.
        public MembershipDto? ActiveMembership { get; set; }
    }

    public class AccountDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = default!;
        public string PhoneNumber { get; set; } = default!;
        public bool IsPlatformAdmin { get; set; }
        public string? Username { get; set; }
        public string? Email { get; set; }

        // True when the password was set by someone else. The website shows "choose your password" first.
        public bool MustChangePassword { get; set; }
    }

    public class MembershipDto
    {
        public int TenantId { get; set; }
        public string TenantSlug { get; set; } = default!;
        public string TenantName { get; set; } = default!;
        public string? TenantLogoUrl { get; set; }

        // Teacher, Assistant or Student.
        public string Role { get; set; } = default!;

        // Assistants: what the teacher allows (names of AssistantPermission). Null for other roles.
        // The website hides what is not allowed; the API checks again on every request.
        public List<string>? Permissions { get; set; }
    }

    // Public information about a teacher, shown on the teacher's own link before login.
    public class TenantBrandingDto
    {
        public string Slug { get; set; } = default!;
        public string DisplayName { get; set; } = default!;
        public string? LogoUrl { get; set; }
        public string? PhotoUrl { get; set; }
        public string? Subject { get; set; }
        public string? Bio { get; set; }
    }

    // The user's own row inside the chosen teacher's database.
    public class TenantProfileDto
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = default!;
        public string PhoneNumber { get; set; } = default!;
        public string Role { get; set; } = default!;
    }
}
