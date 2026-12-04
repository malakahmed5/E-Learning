using ELearning.Core.Contracts;
using ELearning.Core.Entities.Identity;
using ELearning.Services.Abstraction;
using ELearning.Services.Accounts;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Teaching;
using ELearning.Shared.Security;
using ELearning.Shared.Validation;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ELearning.Services.Teaching
{
    // Teacher only: the teacher's assistants.
    // The teacher (or the owner, see TenantAdminService) chooses the assistant's username and first password;
    // the assistant must change the password at the first login.
    public class AssistantService : IAssistantService
    {
        private readonly IELearningDbContext _database;
        private readonly IHubDbContext _hub;
        private readonly ICurrentUser _currentUser;
        private readonly AssistantAccounts _assistantAccounts;
        private readonly StaffAccounts _staffAccounts;

        public AssistantService(
            IELearningDbContext database,
            IHubDbContext hub,
            ICurrentUser currentUser,
            AssistantAccounts assistantAccounts,
            StaffAccounts staffAccounts)
        {
            _database = database;
            _hub = hub;
            _currentUser = currentUser;
            _assistantAccounts = assistantAccounts;
            _staffAccounts = staffAccounts;
        }

        public Task<List<AssistantDto>> ListAsync()
        {
            return _assistantAccounts.ListAsync(_database, _currentUser.TenantId!.Value);
        }

        public Task<Result<CreateAssistantResponse>> CreateAsync(CreateAssistantRequest request)
        {
            return _assistantAccounts.CreateAsync(_database, _currentUser.TenantId!.Value, request);
        }

        public async Task<Result> SetActiveAsync(int assistantUserId, bool isActive)
        {
            var assistant = await _database.Users
                .FirstOrDefaultAsync(u => u.Id == assistantUserId && u.Role == UserRole.Assistant);
            if (assistant is null)
                return TeachingErrors.AssistantNotFound;

            // The hub link is what actually blocks access, so it is changed first.
            // A suspended assistant loses access on the very next request.
            await HubAccounts.SetMembershipActiveAsync(_hub, assistant.HubAccountId, _currentUser.TenantId!.Value, isActive);
            await _hub.SaveChangesAsync();

            assistant.IsActive = isActive;
            await _database.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<Result> SetPermissionsAsync(int assistantUserId, SetPermissionsRequest request)
        {
            var assistant = await _database.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == assistantUserId && u.Role == UserRole.Assistant);
            if (assistant is null)
                return TeachingErrors.AssistantNotFound;

            var membership = await _hub.Memberships.FirstOrDefaultAsync(m =>
                m.AccountId == assistant.HubAccountId && m.TenantId == _currentUser.TenantId && m.Role == MembershipRole.Assistant);
            if (membership is null)
                return TeachingErrors.AssistantNotFound;

            // Works on the assistant's very next request (the permissions are read on every request).
            membership.AssistantPermissions = (int)AssistantPermissions.FromNames(request.Permissions);
            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<Result> ResetPasswordAsync(int assistantUserId, ResetPasswordRequest request)
        {
            var assistant = await _database.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == assistantUserId && u.Role == UserRole.Assistant);
            if (assistant is null)
                return TeachingErrors.AssistantNotFound;

            var account = await _hub.Accounts.FirstAsync(a => a.Id == assistant.HubAccountId);
            var problem = await _staffAccounts.ResetPasswordAsync(account, request.NewPassword);
            if (problem is not null)
                return problem;

            await _hub.SaveChangesAsync();
            return Result.Ok();
        }
    }

    // Adding and listing assistants inside one teacher's database. Used by the teacher (their own database)
    // and by the owner (who opens the teacher's database from the owner's area).
    public class AssistantAccounts
    {
        private readonly IHubDbContext _hub;
        private readonly StaffAccounts _staffAccounts;
        private readonly ILogger<AssistantAccounts> _logger;

        public AssistantAccounts(IHubDbContext hub, StaffAccounts staffAccounts, ILogger<AssistantAccounts> logger)
        {
            _hub = hub;
            _staffAccounts = staffAccounts;
            _logger = logger;
        }

        public async Task<List<AssistantDto>> ListAsync(IELearningDbContext database, int tenantId)
        {
            var assistants = await database.Users
                .AsNoTracking()
                .Where(u => u.Role == UserRole.Assistant)
                .OrderBy(u => u.FullName)
                .ToListAsync();

            // Username and email live in the hub account.
            var accountIds = assistants.Select(a => a.HubAccountId).ToList();
            var logins = await _hub.Accounts
                .Where(a => accountIds.Contains(a.Id))
                .Select(a => new { a.Id, a.Username, a.Email })
                .ToDictionaryAsync(a => a.Id);

            // The permissions live on the membership of this teacher.
            var userIds = assistants.Select(a => a.Id).ToList();
            var permissions = await _hub.Memberships
                .Where(m => m.TenantId == tenantId && m.Role == MembershipRole.Assistant && userIds.Contains(m.TenantUserId))
                .Select(m => new { m.AccountId, m.AssistantPermissions })
                .ToListAsync();

            return assistants.Select(u => new AssistantDto
            {
                Id = u.Id,
                FullName = u.FullName,
                PhoneNumber = u.PhoneNumber,
                Username = logins.GetValueOrDefault(u.HubAccountId)?.Username,
                Email = logins.GetValueOrDefault(u.HubAccountId)?.Email,
                IsActive = u.IsActive,
                Permissions = AssistantPermissions.ToNames((AssistantPermission)(permissions.FirstOrDefault(p => p.AccountId == u.HubAccountId)?.AssistantPermissions ?? 0)),
            }).ToList();
        }

        public async Task<Result<CreateAssistantResponse>> CreateAsync(IELearningDbContext database, int tenantId, CreateAssistantRequest request)
        {
            if (!EgyptianPhone.TryNormalize(request.PhoneNumber, out var phoneNumber))
                return TeachingErrors.InvalidPhone;

            if (await database.Users.AnyAsync(u => u.PhoneNumber == phoneNumber))
                return TeachingErrors.PhoneTaken;

            var fullName = request.FullName.Trim();

            // Step 1 (hub): the login account with username, email and a first password.
            var created = await _staffAccounts.FindOrCreateAsync(phoneNumber, fullName, request.Email, request.Username, request.Password);
            if (created.IsFailure)
                return created.Errors.ToList();
            var account = created.Value.Account;
            await _hub.SaveChangesAsync();

            // Step 2 (teacher's database): the assistant's row.
            var user = new User
            {
                HubAccountId = account.Id,
                Role = UserRole.Assistant,
                FullName = fullName,
                PhoneNumber = phoneNumber,
            };
            database.Users.Add(user);
            await database.SaveChangesAsync();

            // Step 3 (hub): the link that lets this account open this teacher's platform.
            try
            {
                _hub.Memberships.Add(new Membership
                {
                    AccountId = account.Id,
                    TenantId = tenantId,
                    Role = MembershipRole.Assistant,
                    TenantUserId = user.Id,
                    AssistantPermissions = (int)AssistantPermissions.FromNames(request.Permissions),
                });
                await _hub.SaveChangesAsync();
            }
            catch (Exception exception)
            {
                // Undo step 2, so nobody sees an assistant who can never log in.
                _logger.LogError(exception, "Linking a new assistant to tenant {TenantId} failed", tenantId);
                database.Users.Remove(user);
                await database.SaveChangesAsync();
                return TeachingErrors.RegistrationFailed;
            }

            return new CreateAssistantResponse
            {
                Assistant = new AssistantDto
                {
                    Id = user.Id,
                    FullName = user.FullName,
                    PhoneNumber = user.PhoneNumber,
                    Username = account.Username,
                    Email = account.Email,
                    IsActive = user.IsActive,
                    Permissions = AssistantPermissions.ToNames(AssistantPermissions.FromNames(request.Permissions)),
                },
                ExistingAccount = created.Value.ExistingAccount,
            };
        }
    }
}
