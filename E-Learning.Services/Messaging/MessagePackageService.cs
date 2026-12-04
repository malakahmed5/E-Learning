using ELearning.Services.Abstraction;
using ELearning.Services.Admin;
using ELearning.Services.Ai;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Messaging;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Messaging
{
    // Module 8 (docs/15: W3–W5): WhatsApp packages, set by the owner and turned on per teacher until Paymob.
    // Works like the AI packages (Module 6), with one number: messages per month.
    public class MessagePackageService : IMessagePackageService
    {
        private readonly IHubDbContext _hub;
        private readonly ICurrentUser _currentUser;
        private readonly OwnerAudit _audit;
        private readonly TimeProvider _clock;

        public MessagePackageService(IHubDbContext hub, ICurrentUser currentUser, OwnerAudit audit, TimeProvider clock)
        {
            _hub = hub;
            _currentUser = currentUser;
            _audit = audit;
            _clock = clock;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        public async Task<List<MessagePlanDto>> ListPlansAsync()
        {
            var now = Now;
            return await _hub.MessagePlans.AsNoTracking()
                .OrderByDescending(p => p.IsActive).ThenBy(p => p.Price).ThenBy(p => p.Id)
                .Select(p => new MessagePlanDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Price = p.Price,
                    MessagesPerMonth = p.MessagesPerMonth,
                    IsActive = p.IsActive,
                    ActiveTeachers = _hub.MessageSubscriptions.Count(s => s.PlanId == p.Id && s.StartsAt <= now && s.EndsAt > now && s.EndedEarlyAt == null),
                })
                .ToListAsync();
        }

        public async Task<Result<MessagePlanDto>> SavePlanAsync(int? planId, SaveMessagePlanRequest request)
        {
            MessagePlan? plan;
            if (planId is null)
            {
                plan = new MessagePlan();
                _hub.MessagePlans.Add(plan);
            }
            else
            {
                plan = await _hub.MessagePlans.FirstOrDefaultAsync(p => p.Id == planId);
                if (plan is null)
                    return AiErrors.PlanNotFound;
            }
            plan.Name = request.Name.Trim();
            plan.Price = request.Price;
            plan.MessagesPerMonth = request.MessagesPerMonth;
            plan.IsActive = request.IsActive;
            await _hub.SaveChangesAsync();
            _audit.Add(planId is null ? "MessagePlanCreated" : "MessagePlanChanged", "MessagePlan", plan.Id, new { plan.Name, plan.Price, plan.MessagesPerMonth, plan.IsActive });
            await _hub.SaveChangesAsync();
            return (await ListPlansAsync()).Single(p => p.Id == plan.Id);
        }

        public async Task<List<MessageTeacherDto>> ListTeachersAsync()
        {
            var now = Now;
            var teachers = await _hub.Tenants.AsNoTracking().OrderBy(t => t.DisplayName).Select(t => new { t.Id, t.DisplayName, t.Slug }).ToListAsync();
            var current = await Current(now).AsNoTracking().ToListAsync();
            return teachers.Select(t => new MessageTeacherDto
            {
                TenantId = t.Id,
                DisplayName = t.DisplayName,
                Slug = t.Slug,
                Current = current.Where(s => s.TenantId == t.Id).OrderByDescending(s => s.StartsAt).Select(ToDto).FirstOrDefault(),
            }).ToList();
        }

        public async Task<Result<MessageTeacherDto>> ActivateAsync(int tenantId, ActivateMessagePlanRequest request)
        {
            if (!await _hub.Tenants.AnyAsync(t => t.Id == tenantId))
                return AiErrors.TeacherNotFound;
            var plan = await _hub.MessagePlans.FirstOrDefaultAsync(p => p.Id == request.PlanId);
            if (plan is null)
                return AiErrors.PlanNotFound;
            if (!plan.IsActive)
                return AiErrors.PlanHidden;

            var now = Now;
            foreach (var running in await Current(now).Where(s => s.TenantId == tenantId).ToListAsync())
                running.EndedEarlyAt = now;
            var month = new MessageSubscription
            {
                TenantId = tenantId,
                PlanId = plan.Id,
                PlanName = plan.Name,
                Price = plan.Price,
                MessagesLimit = plan.MessagesPerMonth,
                StartsAt = now,
                EndsAt = now.AddDays(AiQuotaService.MonthDays),
                Source = AiSubscriptionSource.Owner,
                ActivatedByAccountId = _currentUser.AccountId,
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            };
            _hub.MessageSubscriptions.Add(month);
            await _hub.SaveChangesAsync();
            _audit.Add("MessagePlanActivated", "Tenant", tenantId, new { plan = plan.Name, month.Id, month.Note });
            await _hub.SaveChangesAsync();
            return (await ListTeachersAsync()).Single(t => t.TenantId == tenantId);
        }

        public async Task<Result> StopAsync(int tenantId)
        {
            var now = Now;
            var running = await Current(now).Where(s => s.TenantId == tenantId).ToListAsync();
            if (running.Count == 0)
                return AiErrors.NothingToStop;
            foreach (var month in running)
                month.EndedEarlyAt = now;
            _audit.Add("MessagePlanStopped", "Tenant", tenantId);
            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<MessagePeriodDto?> CurrentForAsync(int tenantId)
        {
            var month = await Current(Now).AsNoTracking().Where(s => s.TenantId == tenantId).OrderByDescending(s => s.StartsAt).FirstOrDefaultAsync();
            return month is null ? null : ToDto(month);
        }

        // One message from this teacher's month. One guarded update: it succeeds only when a message is left.
        public static async Task<bool> TakeAsync(IHubDbContext hub, int tenantId, DateTime now)
        {
            var month = await hub.MessageSubscriptions.AsNoTracking()
                .Where(s => s.TenantId == tenantId && s.StartsAt <= now && s.EndsAt > now && s.EndedEarlyAt == null)
                .OrderByDescending(s => s.StartsAt)
                .Select(s => (int?)s.Id)
                .FirstOrDefaultAsync();
            if (month is null)
                return false;
            var taken = await hub.MessageSubscriptions.Where(s => s.Id == month && s.MessagesUsed < s.MessagesLimit)
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.MessagesUsed, s => s.MessagesUsed + 1));
            return taken == 1;
        }

        // The send failed: the message comes back to the month.
        public static async Task GiveBackAsync(IHubDbContext hub, int tenantId, DateTime now)
        {
            var month = await hub.MessageSubscriptions.AsNoTracking()
                .Where(s => s.TenantId == tenantId && s.StartsAt <= now && s.EndsAt > now && s.EndedEarlyAt == null)
                .OrderByDescending(s => s.StartsAt)
                .Select(s => (int?)s.Id)
                .FirstOrDefaultAsync();
            if (month is not null)
                await hub.MessageSubscriptions.Where(s => s.Id == month && s.MessagesUsed > 0)
                    .ExecuteUpdateAsync(set => set.SetProperty(s => s.MessagesUsed, s => s.MessagesUsed - 1));
        }

        private IQueryable<MessageSubscription> Current(DateTime now)
        {
            return _hub.MessageSubscriptions.Where(s => s.StartsAt <= now && s.EndsAt > now && s.EndedEarlyAt == null);
        }

        private static MessagePeriodDto ToDto(MessageSubscription s) => new()
        {
            Id = s.Id,
            PlanName = s.PlanName,
            Price = s.Price,
            StartsAt = s.StartsAt,
            EndsAt = s.EndsAt,
            MessagesLimit = s.MessagesLimit,
            MessagesUsed = s.MessagesUsed,
            Source = s.Source.ToString(),
            Note = s.Note,
        };
    }
}
