using ELearning.Core.Contracts;
using ELearning.Services.Abstraction;
using ELearning.Services.Email;
using ELearning.Services.Options;
using ELearning.Services.Security;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.Validation;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ELearning.Services.Auth
{
    // Login for everyone: students, assistants, teachers and the platform team.
    //
    // How login works:
    //   1. The user sends phone number and password.
    //   2. Students get a session right away (on their one allowed device).
    //   3. Staff get a 6-digit code by email and must send it back (two-factor).
    //   4. A session has a short access token and a long refresh token.
    //
    // This file has the login steps. AuthService.Sessions.cs has the session code.
    public partial class AuthService : IAuthService
    {
        private const int LoginCodeLength = 6;

        // A password hash that belongs to nobody. Made once, used only to spend the same time
        // on unknown phone numbers as on real accounts (see LoginAsync).
        private static readonly Lazy<string> DummyPasswordHash = new(() =>
            new PasswordHasher<Account>().HashPassword(new Account(), Guid.NewGuid().ToString()));

        private readonly IHubDbContext _hub;
        private readonly TokenService _tokens;
        private readonly IPasswordHasher<Account> _passwordHasher;
        private readonly Mailer _mailer;
        private readonly ITenantDatabaseManager _tenantDatabases;
        private readonly ILogger<AuthService> _logger;
        private readonly AuthOptions _authOptions;
        private readonly JwtOptions _jwtOptions;
        private readonly TimeProvider _clock;

        public AuthService(
            IHubDbContext hub,
            TokenService tokens,
            IPasswordHasher<Account> passwordHasher,
            Mailer mailer,
            ITenantDatabaseManager tenantDatabases,
            ILogger<AuthService> logger,
            IOptions<AuthOptions> authOptions,
            IOptions<JwtOptions> jwtOptions,
            TimeProvider clock)
        {
            _hub = hub;
            _tokens = tokens;
            _passwordHasher = passwordHasher;
            _mailer = mailer;
            _tenantDatabases = tenantDatabases;
            _logger = logger;
            _authOptions = authOptions.Value;
            _jwtOptions = jwtOptions.Value;
            _clock = clock;
        }

        public async Task<Result<LoginResponse>> LoginAsync(LoginRequest request)
        {
            var account = await FindAccountByLoginAsync(request.Login);

            // No account, or an account that has not set a password yet.
            if (account is null || account.PasswordHash is null)
            {
                // Checking a password is slow on purpose. If we answered at once here, an attacker could
                // tell "this phone has no account" from the fast answer. So we do the same slow work anyway.
                _passwordHasher.VerifyHashedPassword(new Account(), DummyPasswordHash.Value, request.Password);
                return AuthErrors.InvalidCredentials;
            }

            var blockedError = GetBlockedError(account);
            if (blockedError is not null)
                return blockedError;

            var passwordCheck = _passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.Password);
            if (passwordCheck == PasswordVerificationResult.Failed)
            {
                await RegisterFailedAttemptAsync(account);
                return AuthErrors.InvalidCredentials;
            }

            // A student on a second device is stopped here, before any code is sent (owner's rule L7).
            var deviceError = await GuardStudentDeviceAsync(account, request.DeviceId);
            if (deviceError is not null)
                return deviceError;

            // Everyone gets a one-time code by email at every login (owner's rule L1).
            // Important: we do NOT reset the failed-attempt counter here.
            // If we did, someone who knows the password could guess codes forever
            // by logging in again before each lockout. The counter resets only when login is complete.
            return await SendLoginCodeAsync(account, _tokens.CreateChallengeToken(account.Id));
        }

        public async Task<Result> ChangePasswordAsync(int accountId, ChangePasswordRequest request)
        {
            var account = await _hub.Accounts.FirstOrDefaultAsync(a => a.Id == accountId);
            if (account?.PasswordHash is null)
                return AuthErrors.InvalidCredentials;

            if (_passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
            {
                await RegisterFailedAttemptAsync(account);
                return AuthErrors.WrongCurrentPassword;
            }

            if (!PasswordRules.IsStrongEnough(request.NewPassword))
                return AuthErrors.WeakPassword;

            // The person who chose the first password must not be able to keep using it.
            if (_passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.NewPassword) != PasswordVerificationResult.Failed)
                return AuthErrors.SamePassword;

            account.PasswordHash = _passwordHasher.HashPassword(account, request.NewPassword);
            account.MustChangePassword = false;
            account.AccessFailedCount = 0;
            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<Result<LoginResponse>> ResendLoginCodeAsync(ResendLoginCodeRequest request)
        {
            var account = await FindAccountByChallengeAsync(request.ChallengeToken);
            if (account is null)
                return AuthErrors.InvalidChallenge;

            var blockedError = GetBlockedError(account);
            if (blockedError is not null)
                return blockedError;

            if (SentACodeTooRecently(account))
                return AuthErrors.CodeSentTooRecently;

            return await SendLoginCodeAsync(account, request.ChallengeToken);
        }

        public async Task<Result<SessionDto>> VerifyTwoFactorAsync(TwoFactorVerifyRequest request)
        {
            var account = await FindAccountByChallengeAsync(request.ChallengeToken);
            if (account is null)
                return AuthErrors.InvalidChallenge;

            var blockedError = GetBlockedError(account);
            if (blockedError is not null)
                return blockedError;

            var codeIsValid = account.LoginCodeHash is not null
                              && account.LoginCodeExpiresAt is not null
                              && account.LoginCodeExpiresAt > UtcNow()
                              && account.LoginCodeHash == SecureCode.Hash(request.Code);

            if (!codeIsValid)
            {
                // Wrong codes count towards the lockout, so the 6 digits cannot be guessed by trying many.
                await RegisterFailedAttemptAsync(account);
                return AuthErrors.InvalidTwoFactorCode;
            }

            // A code works only once.
            account.LoginCodeHash = null;
            account.LoginCodeExpiresAt = null;
            account.LastLoginAt = UtcNow();

            // Students must come back with the same device id; staff may use any device.
            return await StartSessionAsync(account, request.DeviceId, tenantId: null);
        }

        public async Task<Result> AcceptInviteAsync(AcceptInviteRequest request)
        {
            if (!EgyptianPhone.TryNormalize(request.PhoneNumber, out var phoneNumber))
                return AuthErrors.InvalidInvite;

            if (!PasswordRules.IsStrongEnough(request.Password))
                return AuthErrors.WeakPassword;

            var account = await FindAccountAsync(a => a.PhoneNumber == phoneNumber);
            if (account is null)
                return AuthErrors.InvalidInvite;

            var blockedError = GetBlockedError(account);
            if (blockedError is not null)
                return blockedError;

            var typedCodeHash = SecureCode.Hash(SecureCode.Normalize(request.InviteCode));
            var inviteIsValid = account.InviteCodeHash is not null
                                && account.InviteExpiresAt is not null
                                && account.InviteExpiresAt > UtcNow()
                                && account.InviteCodeHash == typedCodeHash;

            if (!inviteIsValid)
            {
                // Wrong codes count as failed tries, so the code cannot be guessed by trying many.
                await RegisterFailedAttemptAsync(account);
                return AuthErrors.InvalidInvite;
            }

            account.PasswordHash = _passwordHasher.HashPassword(account, request.Password);

            // The code works only once.
            account.InviteCodeHash = null;
            account.InviteExpiresAt = null;
            account.AccessFailedCount = 0;

            // If this was a password reset, old sessions must stop working.
            await RevokeAllRefreshTokensAsync(account.Id);

            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<Result> ForgotPasswordAsync(ForgotPasswordRequest request)
        {
            // Whatever happens below, the answer is the same ("if this number is registered, we sent an email").
            // A different answer would tell a stranger which phone numbers have accounts.
            if (!EgyptianPhone.TryNormalize(request.PhoneNumber, out var phoneNumber))
                return Result.Ok();

            var account = await _hub.Accounts.FirstOrDefaultAsync(a => a.PhoneNumber == phoneNumber);
            if (account is null || !account.IsActive || account.Email is null || SentACodeTooRecently(account))
                return Result.Ok();

            var issued = AccountInvite.Start(account, UtcNow(), TimeSpan.FromMinutes(_authOptions.PasswordResetMinutes));
            account.LastCodeEmailAt = UtcNow();
            await _hub.SaveChangesAsync();

            await _mailer.TrySendAsync(EmailTemplates.PasswordReset(
                account.Email, account.FullName, issued.Code, _authOptions.PasswordResetMinutes));
            return Result.Ok();
        }

        public async Task<Result<TenantBrandingDto>> GetTenantBrandingAsync(string slug)
        {
            var normalizedSlug = slug.Trim().ToLowerInvariant();

            var branding = await _hub.Tenants
                .AsNoTracking()
                .Where(t => t.Slug == normalizedSlug && t.IsActive)
                .Select(t => new TenantBrandingDto
                {
                    Slug = t.Slug,
                    DisplayName = t.DisplayName,
                    LogoUrl = t.LogoUrl,
                    PhotoUrl = t.PhotoUrl,
                    Subject = t.Subject,
                    Bio = t.Bio,
                })
                .FirstOrDefaultAsync();

            if (branding is null)
                return AuthErrors.TenantNotFound;

            return branding;
        }

        // Makes a new login code, saves only its hash, and emails the code.
        private async Task<Result<LoginResponse>> SendLoginCodeAsync(Account account, string challengeToken)
        {
            if (account.Email is null)
                return AuthErrors.EmailMissing;

            var code = SecureCode.GenerateDigits(LoginCodeLength);
            account.LoginCodeHash = SecureCode.Hash(code);
            account.LoginCodeExpiresAt = UtcNow().AddMinutes(_authOptions.LoginCodeMinutes);
            account.LastCodeEmailAt = UtcNow();
            await _hub.SaveChangesAsync();

            var sent = await _mailer.TrySendAsync(EmailTemplates.LoginCode(
                account.Email, account.FullName, code, _authOptions.LoginCodeMinutes));
            if (!sent)
                return AuthErrors.EmailFailed;

            return new LoginResponse
            {
                Status = LoginStatus.TwoFactorRequired,
                ChallengeToken = challengeToken,
                CodeSentTo = Mailer.MaskEmail(account.Email),
            };
        }

        // Stops someone from filling a person's inbox by asking for codes again and again.
        private bool SentACodeTooRecently(Account account)
        {
            return account.LastCodeEmailAt is not null
                   && account.LastCodeEmailAt > UtcNow().AddSeconds(-_authOptions.CodeEmailIntervalSeconds);
        }

        // The login box takes a mobile number, an email or a username. Each is unique on the platform.
        private Task<Account?> FindAccountByLoginAsync(string login)
        {
            var text = login.Trim();

            if (EgyptianPhone.TryNormalize(text, out var phoneNumber))
                return FindAccountAsync(a => a.PhoneNumber == phoneNumber);

            var lowerCase = text.ToLowerInvariant();
            if (lowerCase.Contains('@'))
                return FindAccountAsync(a => a.Email == lowerCase);

            return FindAccountAsync(a => a.Username == lowerCase);
        }

        // Returns an error when the account is not allowed to log in right now, or null when it is fine.
        private Error? GetBlockedError(Account account)
        {
            if (!account.IsActive)
                return AuthErrors.AccountDisabled;

            if (AccountLockout.IsLocked(account, UtcNow()))
                return AuthErrors.AccountLocked;

            // A student caught on two devices stays locked everywhere until an assistant clears the device.
            if (account.Device?.BlockedAt is not null && IsStudentOnly(account))
                return AuthErrors.DeviceBlocked;

            return null;
        }

        // Counts a wrong try. After too many in a row, the account is locked for a while.
        private async Task RegisterFailedAttemptAsync(Account account)
        {
            AccountLockout.RegisterFailure(account, _authOptions, UtcNow());
            await _hub.SaveChangesAsync();
        }

        private async Task<Account?> FindAccountByChallengeAsync(string challengeToken)
        {
            var accountId = await _tokens.ReadChallengeTokenAsync(challengeToken);
            if (accountId is null)
                return null;

            return await FindAccountAsync(a => a.Id == accountId);
        }

        // Loads an account together with its teachers and its linked device.
        private Task<Account?> FindAccountAsync(System.Linq.Expressions.Expression<Func<Account, bool>> filter)
        {
            return _hub.Accounts
                .Include(a => a.Memberships)
                    .ThenInclude(m => m.Tenant)
                .Include(a => a.Device)
                .FirstOrDefaultAsync(filter);
        }

        private DateTime UtcNow()
        {
            return _clock.GetUtcNow().UtcDateTime;
        }
    }
}
