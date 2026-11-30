using ELearning.Services.Email;
using ELearning.Services.Security;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.Validation;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Accounts
{
    // Login accounts made by someone else: the owner makes teachers and assistants, the teacher makes assistants.
    // The maker chooses the username and a first password; the person must change the password at the first login
    // (owner's decision of 2026-11-26), so nobody else keeps knowing it.
    public class StaffAccounts
    {
        private readonly IHubDbContext _hub;
        private readonly IPasswordHasher<Account> _passwordHasher;
        private readonly TimeProvider _clock;

        public StaffAccounts(IHubDbContext hub, IPasswordHasher<Account> passwordHasher, TimeProvider clock)
        {
            _hub = hub;
            _passwordHasher = passwordHasher;
            _clock = clock;
        }

        // Finds the person by phone or adds them (not saved yet). A person who already has a password
        // (for example a teacher of a second subject) keeps their username, email and password unchanged.
        public async Task<Result<NewStaffAccount>> FindOrCreateAsync(string phoneNumber, string fullName, string email, string username, string password)
        {
            if (!LoginNames.TryNormalizeUsername(username, out var normalizedUsername))
                return AccountErrors.InvalidUsername;

            if (!PasswordRules.IsStrongEnough(password))
                return Error.Validation("Auth.WeakPassword", "The password must be at least 8 characters and contain a letter and a digit.");

            var normalizedEmail = Mailer.Normalize(email);
            var account = await _hub.Accounts.FirstOrDefaultAsync(a => a.PhoneNumber == phoneNumber);

            if (account?.PasswordHash is not null)
                return new NewStaffAccount(account, ExistingAccount: true);

            if (await _hub.Accounts.AnyAsync(a => a.Username == normalizedUsername && a.PhoneNumber != phoneNumber))
                return AccountErrors.UsernameTaken;

            if (await _hub.Accounts.AnyAsync(a => a.Email == normalizedEmail && a.PhoneNumber != phoneNumber))
                return AccountErrors.EmailTaken;

            if (account is null)
            {
                account = new Account { FullName = fullName, PhoneNumber = phoneNumber };
                _hub.Accounts.Add(account);
            }

            account.Username = normalizedUsername;
            account.Email = normalizedEmail;
            account.PasswordHash = _passwordHasher.HashPassword(account, password);
            account.MustChangePassword = true;
            return new NewStaffAccount(account, ExistingAccount: false);
        }

        // The owner or the teacher sets a new first password (forgotten password, or a new person on the job).
        // Old sessions end, any lock is lifted, and the person must choose their own password again. The caller saves.
        public async Task<Error?> ResetPasswordAsync(Account account, string newPassword)
        {
            if (!PasswordRules.IsStrongEnough(newPassword))
                return Error.Validation("Auth.WeakPassword", "The password must be at least 8 characters and contain a letter and a digit.");

            account.PasswordHash = _passwordHasher.HashPassword(account, newPassword);
            account.MustChangePassword = true;
            account.AccessFailedCount = 0;
            account.LockoutEndsAt = null;

            var now = _clock.GetUtcNow().UtcDateTime;
            var openTokens = await _hub.RefreshTokens.Where(t => t.AccountId == account.Id && t.RevokedAt == null).ToListAsync();
            foreach (var token in openTokens)
                token.RevokedAt = now;

            return null;
        }

        // Sets the email of an account. Allowed when the account is new or not activated yet (no password),
        // or when it has no email at all. An activated account keeps its email, so nobody can send another
        // person's login codes to a different inbox. Returns an error when the email belongs to someone else.
        public async Task<Error?> SetEmailAsync(Account account, string? email, bool allowReplace = false)
        {
            if (string.IsNullOrWhiteSpace(email))
                return null;

            var normalized = Mailer.Normalize(email);
            if (account.Email == normalized)
                return null;

            if (await _hub.Accounts.AnyAsync(a => a.Email == normalized && a.Id != account.Id))
                return AccountErrors.EmailTaken;

            if (account.PasswordHash is null || account.Email is null || allowReplace)
                account.Email = normalized;

            return null;
        }
    }

    public sealed record NewStaffAccount(Account Account, bool ExistingAccount);

    public static class AccountErrors
    {
        public static Error InvalidUsername => Error.Validation("User.InvalidUsername", "The username must be 3 to 30 English letters, digits, dots, dashes or underscores.");
        public static Error UsernameTaken => Error.Conflict("User.UsernameTaken", "Another account already has this username.");
        public static Error EmailTaken => Error.Conflict("User.EmailTaken", "Another account already has this email.");
    }
}
