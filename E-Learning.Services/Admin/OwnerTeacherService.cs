using ELearning.Core.Contracts;
using ELearning.Services.Abstraction;
using ELearning.Services.Options;
using ELearning.Services.Tracking;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Admin;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ELearning.Services.Admin
{
    // Module 11 (docs/16: O2, O4, O8).
    public class OwnerTeacherService : IOwnerTeacherService
    {
        private const int MonthsShown = 12;
        private const int StudentsShown = 1000;
        private const double AlmostUsed = 0.8;
        private static Error TeacherNotFound => Error.NotFound("Owner.TeacherNotFound", "This teacher was not found.");

        private readonly IHubDbContext _hub;
        private readonly ITenantDatabaseManager _databases;
        private readonly PlatformOptions _platform;
        private readonly TimeProvider _clock;
        private readonly ILogger<OwnerTeacherService> _logger;

        public OwnerTeacherService(IHubDbContext hub, ITenantDatabaseManager databases, IOptions<PlatformOptions> platform, TimeProvider clock, ILogger<OwnerTeacherService> logger)
        {
            _hub = hub;
            _databases = databases;
            _platform = platform.Value;
            _clock = clock;
            _logger = logger;
        }

        public async Task<OwnerGrowthDto> GrowthAsync()
        {
            var now = Now();
            var result = new OwnerGrowthDto { Months = await MonthsAsync(null) };

            var ai = await _hub.AiSubscriptions.AsNoTracking().Include(s => s.Tenant)
                .Where(s => s.StartsAt <= now && s.EndsAt > now && s.EndedEarlyAt == null).ToListAsync();
            foreach (var s in ai)
            {
                Add("Questions", s.TenantId, s.Tenant.DisplayName, s.PlanName, s.QuestionsUsed, s.QuestionsLimit, s.EndsAt);
                Add("Gradings", s.TenantId, s.Tenant.DisplayName, s.PlanName, s.GradingsUsed, s.GradingsLimit, s.EndsAt);
            }
            var messages = await _hub.MessageSubscriptions.AsNoTracking().Include(s => s.Tenant)
                .Where(s => s.StartsAt <= now && s.EndsAt > now && s.EndedEarlyAt == null).ToListAsync();
            foreach (var s in messages)
                Add("Messages", s.TenantId, s.Tenant.DisplayName, s.PlanName, s.MessagesUsed, s.MessagesLimit, s.EndsAt);

            result.Alerts = result.Alerts.OrderByDescending(a => (double)a.Used / a.Limit).ThenBy(a => a.DisplayName).ToList();
            return result;

            void Add(string kind, int tenantId, string name, string plan, int used, int limit, DateTime endsAt)
            {
                if (limit > 0 && used >= limit * AlmostUsed)
                    result.Alerts.Add(new PackageAlertDto { Kind = kind, TenantId = tenantId, DisplayName = name, PlanName = plan, Used = used, Limit = limit, EndsAt = endsAt });
            }
        }

        public async Task<Result<OwnerTeacherDto>> GetAsync(int tenantId)
        {
            var now = Now();
            var fee = _platform.StudentMonthlyFee;
            var tenant = await _hub.Tenants.AsNoTracking().Where(t => t.Id == tenantId)
                .Select(t => new
                {
                    t.DisplayName, t.Slug, t.IsActive, t.CreatedAt, t.ConnectionString,
                    Teacher = t.Memberships.Where(m => m.Role == MembershipRole.Teacher).Select(m => m.Account).FirstOrDefault(),
                    Assistants = t.Memberships.Where(m => m.Role == MembershipRole.Assistant && m.IsActive).Select(m => m.Account.FullName).ToList(),
                    Students = t.Memberships.Count(m => m.Role == MembershipRole.Student),
                })
                .FirstOrDefaultAsync();
            if (tenant is null)
                return TeacherNotFound;

            var paid = _hub.Codes.Where(c => c.Status == CodeStatus.Used && c.UsedInTenantId == tenantId && c.Batch.Type == CodeType.Subscription30);
            var ai = await _hub.AiSubscriptions.AsNoTracking()
                .Where(s => s.TenantId == tenantId && s.StartsAt <= now && s.EndsAt > now && s.EndedEarlyAt == null)
                .OrderByDescending(s => s.StartsAt).FirstOrDefaultAsync();
            var whatsApp = await _hub.MessageSubscriptions.AsNoTracking()
                .Where(s => s.TenantId == tenantId && s.StartsAt <= now && s.EndsAt > now && s.EndedEarlyAt == null)
                .OrderByDescending(s => s.StartsAt).FirstOrDefaultAsync();

            var result = new OwnerTeacherDto
            {
                TenantId = tenantId,
                DisplayName = tenant.DisplayName,
                Slug = tenant.Slug,
                IsActive = tenant.IsActive,
                JoinedAt = tenant.CreatedAt,
                TeacherName = tenant.Teacher?.FullName,
                TeacherUsername = tenant.Teacher?.Username,
                TeacherPhone = tenant.Teacher?.PhoneNumber,
                LastLoginAt = tenant.Teacher?.LastLoginAt,
                Students = tenant.Students,
                Assistants = tenant.Assistants.OrderBy(n => n).ToList(),
                CodesGiven = await _hub.Codes.CountAsync(c => c.Batch.AssignedTenantId == tenantId && c.Status != CodeStatus.Voided),
                CodesLeft = await _hub.Codes.CountAsync(c => c.Batch.AssignedTenantId == tenantId && c.Status == CodeStatus.Available && (c.Batch.RedeemBefore == null || c.Batch.RedeemBefore > now)),
                PaidCodesUsed = await paid.CountAsync(),
                Income = await paid.SumAsync(c => c.UsedPrice ?? fee),
                AiPackage = ai is null ? null : new OwnerPackageDto
                {
                    PlanName = ai.PlanName, Price = ai.Price, EndsAt = ai.EndsAt, QuestionsUsed = ai.QuestionsUsed, QuestionsLimit = ai.QuestionsLimit,
                    GradingsUsed = ai.GradingsUsed, GradingsLimit = ai.GradingsLimit,
                },
                WhatsAppPackage = whatsApp is null ? null : new OwnerPackageDto
                {
                    PlanName = whatsApp.PlanName, Price = whatsApp.Price, EndsAt = whatsApp.EndsAt, MessagesUsed = whatsApp.MessagesUsed, MessagesLimit = whatsApp.MessagesLimit,
                },
                Months = await MonthsAsync(tenantId),
            };

            try
            {
                await using var database = _databases.Open(tenant.ConnectionString);
                var groups = await database.Groups.AsNoTracking().Where(g => g.IsActive).OrderBy(g => g.GradeLevel).ThenBy(g => g.Name)
                    .Select(g => new OwnerGroupDto
                    {
                        Name = g.Name, GradeLevel = (int)g.GradeLevel, Students = g.Students.Count(s => s.User.IsActive),
                        ActiveSubscriptions = g.Students.Count(s => s.User.IsActive && s.AccessEndsAt > now),
                    }).ToListAsync();
                result.ActiveSubscriptions = await database.Students.CountAsync(s => s.AccessEndsAt != null && s.AccessEndsAt > now);
                result.EndedSubscriptions = await database.Students.CountAsync(s => s.AccessEndsAt != null && s.AccessEndsAt <= now);
                result.NotActivated = await database.Students.CountAsync(s => s.AccessEndsAt == null);
                result.StudentList = await database.Students.AsNoTracking().OrderBy(s => s.User.FullName).Take(StudentsShown)
                    .Select(s => new OwnerStudentDto
                    {
                        AccountId = s.User.HubAccountId, FullName = s.User.FullName, PhoneNumber = s.User.PhoneNumber, GroupName = s.Group.Name,
                        IsActive = s.User.IsActive, AccessEndsAt = s.AccessEndsAt,
                    }).ToListAsync();
                var ids = result.StudentList.Select(s => s.AccountId).ToList();
                var devices = await _hub.AccountDevices.AsNoTracking().Where(d => ids.Contains(d.AccountId)).Select(d => new { d.AccountId, d.BlockedAt }).ToListAsync();
                var byAccount = devices.ToDictionary(d => d.AccountId);
                foreach (var student in result.StudentList)
                {
                    if (!byAccount.TryGetValue(student.AccountId, out var device))
                        continue;
                    student.HasDevice = true;
                    student.DeviceLocked = device.BlockedAt != null;
                }
                result.Groups = groups;
            }
            catch (Exception exception)
            {
                // The rest of the page still works.
                _logger.LogWarning(exception, "Could not read the database of teacher {TenantId} for the owner's page", tenantId);
                result.StudentList = [];
            }
            return result;
        }

        private async Task<List<GrowthMonthDto>> MonthsAsync(int? tenantId)
        {
            var today = LessonCalendar.EgyptToday(_clock);
            var start = new DateOnly(today.Year, today.Month, 1).AddMonths(-(MonthsShown - 1));
            var startUtc = Utc(start);
            var joins = await _hub.Memberships.AsNoTracking()
                .Where(m => m.Role == MembershipRole.Student && m.CreatedAt >= startUtc && (tenantId == null || m.TenantId == tenantId))
                .Select(m => m.CreatedAt).ToListAsync();
            var codes = await _hub.Codes.AsNoTracking()
                .Where(c => c.Status == CodeStatus.Used && c.Batch.Type == CodeType.Subscription30 && c.UsedAt >= startUtc && (tenantId == null || c.UsedInTenantId == tenantId))
                .Select(c => c.UsedAt!.Value).ToListAsync();
            return Enumerable.Range(0, MonthsShown).Select(i =>
            {
                var month = start.AddMonths(i);
                var from = Utc(month);
                var to = Utc(month.AddMonths(1));
                return new GrowthMonthDto { Month = month, NewStudents = joins.Count(x => x >= from && x < to), PaidCodes = codes.Count(x => x >= from && x < to) };
            }).ToList();
        }

        private DateTime Now() => _clock.GetUtcNow().UtcDateTime;

        private static DateTime Utc(DateOnly day) => LessonCalendar.EgyptToUtc(day.ToDateTime(TimeOnly.MinValue));
    }
}
