using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Auth;

namespace ELearning.Services.Abstraction
{
    // Login and sessions. Works only with the hub database.
    public interface IAuthService
    {
        // Step 1 of login: phone number and password. Staff then get a code by email.
        Task<Result<LoginResponse>> LoginAsync(LoginRequest request);

        // Staff only: sends a new login code (at most once a minute).
        Task<Result<LoginResponse>> ResendLoginCodeAsync(ResendLoginCodeRequest request);

        // Staff only, step 2 of login: checks the emailed 6-digit code and starts the session.
        Task<Result<SessionDto>> VerifyTwoFactorAsync(TwoFactorVerifyRequest request);

        // Gives a new session from a refresh token. Also used to choose or switch teacher.
        Task<Result<SessionDto>> RefreshAsync(RefreshRequest request);

        Task<Result> LogoutAsync(LogoutRequest request);

        // A logged-in person changes their own password.
        Task<Result> ChangePasswordAsync(int accountId, ChangePasswordRequest request);

        // Sets a password with a one-time "forgot password" code.
        Task<Result> AcceptInviteAsync(AcceptInviteRequest request);

        // Emails a password reset code. Always answers the same way, so nobody can find out which numbers have accounts.
        Task<Result> ForgotPasswordAsync(ForgotPasswordRequest request);

        // Public: the teacher's name and logo for the teacher's own link.
        Task<Result<TenantBrandingDto>> GetTenantBrandingAsync(string slug);
    }

    // Reads the user's own data inside the chosen teacher's database.
    public interface IProfileService
    {
        Task<Result<TenantProfileDto>> GetMyProfileAsync();
    }
}
