namespace ELearningHub.Core.Entities
{
    // One person, one login. The same account can belong to several teachers (see Membership).
    public class Account : HubEntity
    {
        public string FullName { get; set; } = default!;

        // Unique across the whole platform.
        public string PhoneNumber { get; set; } = default!;

        // Login name of teachers, assistants and the owner (lower case, unique). Students log in with phone or email.
        public string? Username { get; set; }

        // Where codes are emailed (login code, invite, password reset). Stored in lower case.
        // Required for everyone: every login sends a one-time code here. Unique (one email, one account).
        public string? Email { get; set; }

        // Null until the account is activated.
        public string? PasswordHash { get; set; }
        public bool IsActive { get; set; } = true;

        // The platform owner's team.
        public bool IsPlatformAdmin { get; set; }

        // True when someone else set the password (the owner or the teacher). The person must choose their own
        // password before doing anything else.
        public bool MustChangePassword { get; set; }

        // Staff (teacher, assistant, admin) set their first password with a one-time invite code.
        // We store only a hash of the code, never the code itself.
        public string? InviteCodeHash { get; set; }
        public DateTime? InviteExpiresAt { get; set; }

        // Two-factor (teachers, assistants, platform team): after the password, a 6-digit code is emailed.
        // Only its hash is stored. It works once and for a few minutes.
        public string? LoginCodeHash { get; set; }
        public DateTime? LoginCodeExpiresAt { get; set; }

        // When the last code email (login code or password reset) was sent. Limits resending to once a minute.
        public DateTime? LastCodeEmailAt { get; set; }

        // When the person last finished a login (password + emailed code). Shown in the owner's area.
        public DateTime? LastLoginAt { get; set; }

        // Login lockout.
        public int AccessFailedCount { get; set; }
        public DateTime? LockoutEndsAt { get; set; }

        public ICollection<Membership> Memberships { get; set; } = [];
        public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
        public AccountDevice? Device { get; set; }
    }
}
