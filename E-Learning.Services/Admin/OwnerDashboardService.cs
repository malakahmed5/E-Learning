using ELearning.Core.Contracts;
using ELearning.Services.Abstraction;
using ELearning.Services.Options;
using ELearning.Services.Tracking;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Codes;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ELearning.Services.Admin
{
    // The owner's dashboard: numbers about the whole platform, each teacher, and security.
    //
    // Most numbers come from the hub. Subscriptions and groups live in each teacher's own database,
    // so those are read teacher by teacher. A teacher database that cannot be read is listed instead of
    // breaking the whole page. (For a few hundred teachers this is fine; later it can be cached.)
    public class OwnerDashboardService : IOwnerDashboardService
    {
        private const int WeeksInChart = 8;
        private const int RecentActionsShown = 50;

        private readonly IHubDbContext _hub;
        private readonly ITenantDatabaseManager _tenantDatabases;
        private readonly OwnerAudit _audit;
        private readonly PlatformOptions _platform;
        private readonly TimeProvider _clock;
        private readonly ILogger<OwnerDashboardService> _logger;

        public OwnerDashboardService(
            IHubDbContext hub,
            ITenantDatabaseManager tenantDatabases,
            OwnerAudit audit,
            IOptions<PlatformOptions> platform,
            TimeProvider clock,
            ILogger<OwnerDashboardService> logger)
        {
            _hub = hub;
            _tenantDatabases = tenantDatabases;
            _audit = audit;
            _platform = platform.Value;
            _clock = clock;
            _logger = logger;
        }

        public async Task<DashboardOverviewDto> GetOverviewAsync()
        {
            var now = UtcNow();
            var tenants = await _hub.Tenants.AsNoTracking().Select(t => new { t.DisplayName, t.IsActive, t.ConnectionString }).ToListAsync();

            var studentMemberships = _hub.Memberships.Where(m => m.Role == MembershipRole.Student);
            var codeCounts = await CodeCountsAsync(tenantId: null);

            var overview = new DashboardOverviewDto
            {
                Teachers = tenants.Count,
                ActiveTeachers = tenants.Count(t => t.IsActive),
                Assistants = await _hub.Memberships.CountAsync(m => m.Role == MembershipRole.Assistant && m.IsActive),
                Students = await studentMemberships.Select(m => m.AccountId).Distinct().CountAsync(),
                NewStudentsThisWeek = await studentMemberships.Where(m => m.CreatedAt >= now.AddDays(-7)).Select(m => m.AccountId).Distinct().CountAsync(),
                CodesAvailable = await _hub.Codes.CountAsync(c => c.Status == CodeStatus.Available && (c.Batch.RedeemBefore == null || c.Batch.RedeemBefore > now)),
                FreeWeekCodesUsed = codeCounts.FreeWeek,
                PaidCodesUsed = codeCounts.Paid,
                MonthlyFee = _platform.StudentMonthlyFee,
                ExpectedIncome = codeCounts.Income,
                NewStudentsByWeek = await NewStudentsByWeekAsync(now),
            };

            foreach (var tenant in tenants)
            {
                var numbers = await ReadTenantNumbersAsync(tenant.ConnectionString, now);
                if (numbers is null)
                {
                    overview.UnreachableTeachers.Add(tenant.DisplayName);
                    continue;
                }
                overview.ActiveSubscriptions += numbers.ActiveSubscriptions;
                overview.EndedSubscriptions += numbers.EndedSubscriptions;
                overview.NotActivated += numbers.NotActivated;
            }

            return overview;
        }

        public async Task<List<DashboardTeacherDto>> ListTeachersAsync()
        {
            var now = UtcNow();
            var tenants = await _hub.Tenants
                .AsNoTracking()
                .OrderBy(t => t.DisplayName)
                .Select(t => new
                {
                    t.Id,
                    t.DisplayName,
                    t.Slug,
                    t.IsActive,
                    t.ConnectionString,
                    Teacher = t.Memberships.Where(m => m.Role == MembershipRole.Teacher).Select(m => m.Account).FirstOrDefault(),
                    Assistants = t.Memberships.Count(m => m.Role == MembershipRole.Assistant && m.IsActive),
                    Students = t.Memberships.Count(m => m.Role == MembershipRole.Student),
                })
                .ToListAsync();

            var result = new List<DashboardTeacherDto>();
            foreach (var tenant in tenants)
            {
                var codes = await CodeCountsAsync(tenant.Id);
                var numbers = await ReadTenantNumbersAsync(tenant.ConnectionString, now);
                result.Add(new DashboardTeacherDto
                {
                    TenantId = tenant.Id,
                    DisplayName = tenant.DisplayName,
                    Slug = tenant.Slug,
                    IsActive = tenant.IsActive,
                    TeacherName = tenant.Teacher?.FullName,
                    TeacherUsername = tenant.Teacher?.Username,
                    TeacherLastLoginAt = tenant.Teacher?.LastLoginAt,
                    Assistants = tenant.Assistants,
                    Students = tenant.Students,
                    ActiveSubscriptions = numbers?.ActiveSubscriptions ?? 0,
                    Groups = numbers?.Groups,
                    FreeWeekCodesUsed = codes.FreeWeek,
                    PaidCodesUsed = codes.Paid,
                    ExpectedIncome = codes.Income,
                });
            }
            return result;
        }

        public async Task<DashboardSecurityDto> GetSecurityAsync()
        {
            var now = UtcNow();

            var deviceLocks = await _hub.AccountDevices
                .AsNoTracking()
                .Where(d => d.BlockedAt != null)
                .OrderByDescending(d => d.BlockedAt)
                .Select(d => new LockedAccountDto
                {
                    AccountId = d.AccountId,
                    FullName = d.Account.FullName,
                    PhoneNumber = d.Account.PhoneNumber,
                    LockedAt = d.BlockedAt!.Value,
                    Teachers = d.Account.Memberships.Select(m => m.Tenant.DisplayName).ToList(),
                })
                .ToListAsync();

            var passwordLocks = await _hub.Accounts
                .AsNoTracking()
                .Where(a => a.LockoutEndsAt != null && a.LockoutEndsAt > now)
                .OrderByDescending(a => a.LockoutEndsAt)
                .Select(a => new LockedAccountDto
                {
                    AccountId = a.Id,
                    FullName = a.FullName,
                    PhoneNumber = a.PhoneNumber,
                    LockedAt = a.UpdatedAt ?? a.CreatedAt,
                    LockedUntil = a.LockoutEndsAt,
                    Teachers = a.Memberships.Select(m => m.Tenant.DisplayName).ToList(),
                })
                .ToListAsync();

            var recent = await _hub.AuditLogs
                .AsNoTracking()
                .OrderByDescending(l => l.CreatedAt)
                .ThenByDescending(l => l.Id)
                .Take(RecentActionsShown)
                .Select(l => new PlatformAuditLogDto
                {
                    Id = l.Id,
                    AccountName = l.Account != null ? l.Account.FullName : null,
                    Action = l.Action,
                    EntityName = l.EntityName,
                    EntityId = l.EntityId,
                    Details = l.Details,
                    CreatedAt = l.CreatedAt,
                })
                .ToListAsync();

            return new DashboardSecurityDto { DeviceLocks = deviceLocks, PasswordLocks = passwordLocks, RecentActions = recent };
        }

        // Lifts the "too many wrong tries" lock now instead of waiting for it to end.
        public async Task<Result> UnlockAccountAsync(int accountId)
        {
            var account = await _hub.Accounts.FirstOrDefaultAsync(a => a.Id == accountId);
            if (account is null)
                return Error.NotFound("Account.NotFound", "This account was not found.");

            account.AccessFailedCount = 0;
            account.LockoutEndsAt = null;
            _audit.Add("AccountUnlocked", nameof(Account), accountId);
            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        // Clears a student's device (also lifts a "two devices" lock); the next login links the new device.
        // The same as the assistant's button, for when the owner handles it directly.
        public async Task<Result> ClearDeviceAsync(int accountId)
        {
            var device = await _hub.AccountDevices.FirstOrDefaultAsync(d => d.AccountId == accountId);
            if (device is null)
                return Error.Conflict("Device.NotLinked", "This account has no linked device.");

            _hub.AccountDevices.Remove(device);
            var openTokens = await _hub.RefreshTokens.Where(t => t.AccountId == accountId && t.RevokedAt == null).ToListAsync();
            foreach (var token in openTokens)
                token.RevokedAt = UtcNow();

            _audit.Add("DeviceCleared", nameof(Account), accountId);
            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        private sealed record CodeCounts(int FreeWeek, int Paid, decimal Income);

        // Codes used, all teachers or one teacher.
        private async Task<CodeCounts> CodeCountsAsync(int? tenantId)
        {
            var used = _hub.Codes.Where(c => c.Status == CodeStatus.Used);
            if (tenantId is not null)
                used = used.Where(c => c.UsedInTenantId == tenantId);

            var fee = _platform.StudentMonthlyFee;
            var byType = await used
                .GroupBy(c => c.Batch.Type)
                .Select(g => new { Type = g.Key, Count = g.Count(), Income = g.Sum(c => c.UsedPrice ?? fee) })
                .ToListAsync();

            return new CodeCounts(
                byType.Where(x => x.Type == CodeType.FreeWeek).Sum(x => x.Count),
                byType.Where(x => x.Type == CodeType.Subscription30).Sum(x => x.Count),
                byType.Where(x => x.Type == CodeType.Subscription30).Sum(x => x.Income));
        }

        private async Task<List<WeekCountDto>> NewStudentsByWeekAsync(DateTime now)
        {
            var thisWeek = LessonCalendar.WeekStart(LessonCalendar.ToEgyptDate(now));
            var firstWeek = thisWeek.AddDays(-7 * (WeeksInChart - 1));
            var from = firstWeek.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-3);

            var joinTimes = await _hub.Memberships
                .Where(m => m.Role == MembershipRole.Student && m.CreatedAt >= from)
                .Select(m => m.CreatedAt)
                .ToListAsync();

            var weeks = Enumerable.Range(0, WeeksInChart).Select(i => new WeekCountDto { WeekStart = firstWeek.AddDays(7 * i) }).ToList();
            foreach (var joined in joinTimes)
            {
                var week = LessonCalendar.WeekStart(LessonCalendar.ToEgyptDate(new DateTimeOffset(joined, TimeSpan.Zero)));
                var slot = weeks.FirstOrDefault(w => w.WeekStart == week);
                if (slot is not null)
                    slot.Count++;
            }
            return weeks;
        }

        private sealed record TenantNumbers(int ActiveSubscriptions, int EndedSubscriptions, int NotActivated, int Groups);

        private async Task<TenantNumbers?> ReadTenantNumbersAsync(string connectionString, DateTime now)
        {
            try
            {
                await using var database = _tenantDatabases.Open(connectionString);
                var students = database.Students.AsNoTracking();
                return new TenantNumbers(
                    await students.CountAsync(s => s.AccessEndsAt != null && s.AccessEndsAt > now),
                    await students.CountAsync(s => s.AccessEndsAt != null && s.AccessEndsAt <= now),
                    await students.CountAsync(s => s.AccessEndsAt == null),
                    await database.Groups.CountAsync(g => g.IsActive));
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Could not read a teacher database for the owner's dashboard");
                return null;
            }
        }

        private DateTime UtcNow()
        {
            return _clock.GetUtcNow().UtcDateTime;
        }
    }
}
