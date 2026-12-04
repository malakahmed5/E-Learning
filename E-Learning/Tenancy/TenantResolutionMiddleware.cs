using ELearning.Shared.Security;
using ELearningHub.Core.Entities;
using ELearningHub.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ELearning.API.Tenancy
{
    // Runs on every request, after the login token was checked.
    //
    // When the token says "this user chose teacher X", this middleware:
    //   1. Checks in the hub that the user still belongs to teacher X and nothing is turned off.
    //   2. Reads where teacher X's database is.
    //   3. Stores it, so the database used by this request is teacher X's database.
    //
    // The check is done on every request on purpose (no caching):
    // when a teacher suspends an assistant, the assistant must lose access at once.
    public class TenantResolutionMiddleware
    {
        private readonly RequestDelegate _next;

        public TenantResolutionMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context, TenantContext tenantContext, HubDbContext hub)
        {
            var hasTenant = int.TryParse(context.User.FindFirst(AppClaims.TenantId)?.Value, out var tenantId);
            var hasAccount = int.TryParse(context.User.FindFirst(AppClaims.AccountId)?.Value, out var accountId);

            // No teacher chosen (or not logged in): nothing to do here.
            if (!hasTenant || !hasAccount)
            {
                await _next(context);
                return;
            }

            var access = await hub.Memberships
                .AsNoTracking()
                .Where(m => m.AccountId == accountId
                            && m.TenantId == tenantId
                            && m.IsActive
                            && m.Account.IsActive
                            && m.Tenant.IsActive)
                .Select(m => new
                {
                    Tenant = new TenantInfo(m.Tenant.Id, m.Tenant.Slug, m.Tenant.ConnectionString),
                    m.Account.MustChangePassword,
                    m.Role,
                    m.AssistantPermissions,
                    DeviceBlocked = m.Role == MembershipRole.Student && m.Account.Device != null && m.Account.Device.BlockedAt != null,
                })
                .FirstOrDefaultAsync(context.RequestAborted);

            if (access is null)
            {
                await WriteForbiddenAsync(context, "Auth.TenantNotAvailable", "You cannot open this teacher's platform.");
                return;
            }

            // A student caught on two devices is stopped at once, even with a token that has not expired yet.
            if (access.DeviceBlocked)
            {
                await WriteForbiddenAsync(context, "Auth.DeviceBlocked", "This account was used on a second device, so it is locked.");
                return;
            }

            // Someone else chose this password: nothing works until the person chooses their own.
            if (access.MustChangePassword && !IsAllowedBeforePasswordChange(context.Request.Path))
            {
                await WriteForbiddenAsync(context, "Auth.PasswordChangeRequired", "Choose your own password first.");
                return;
            }

            tenantContext.Set(access.Tenant);
            if (access.Role == MembershipRole.Assistant)
                tenantContext.SetPermissions((ELearning.Shared.Security.AssistantPermission)access.AssistantPermissions);
            await _next(context);
        }

        // Changing the password and reading one's own profile must keep working while the change is required.
        private static bool IsAllowedBeforePasswordChange(PathString path)
        {
            return path.StartsWithSegments("/api/profile") || path.StartsWithSegments("/api/account");
        }

        // The token is still valid, but access was taken away after login.
        private static async Task WriteForbiddenAsync(HttpContext context, string code, string detail)
        {
            var problem = new ProblemDetails
            {
                Title = code,
                Status = StatusCodes.Status403Forbidden,
                Detail = detail,
                Instance = context.Request.Path,
            };
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(problem);
        }
    }
}
