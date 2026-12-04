using ELearning.Services.Abstraction;
using ELearning.Services.Admin;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Ai;
using ELearning.Shared.Security;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Ai
{
    public static class AiErrors
    {
        public static Error PlanNotFound => Error.NotFound("Ai.PlanNotFound", "This package was not found.");
        public static Error PlanHidden => Error.Conflict("Ai.PlanHidden", "This package is hidden and cannot be given any more.");
        public static Error TeacherNotFound => Error.NotFound("Ai.TeacherNotFound", "This teacher was not found.");
        public static Error NothingToStop => Error.NotFound("Ai.NothingToStop", "This teacher has no package this month.");
        public static Error NoPackage => Error.Conflict("Ai.NoPackage", "There is no AI package this month. Manual grading still works.");
        public static Error QuestionsUsedUp => Error.Conflict("Ai.QuestionsUsedUp", "This month's AI questions are used up. They come back with next month's package.");
        public static Error GradingsUsedUp => Error.Conflict("Ai.GradingsUsedUp", "This month's AI gradings are used up. Manual grading still works.");
    }

    // Module 6 (docs/13: A2–A8): monthly packages. The owner sets the packages and, until Paymob (Module 10),
    // turns a package on for a teacher. Every AI use takes from the teacher's month and is recorded with who did it.
    public class AiQuotaService : IAiQuotaService
    {
        public const int MonthDays = 30;

        private readonly IHubDbContext _hub;
        private readonly ICurrentUser _currentUser;
        private readonly OwnerAudit _audit;
        private readonly TimeProvider _clock;

        public AiQuotaService(IHubDbContext hub, ICurrentUser currentUser, OwnerAudit audit, TimeProvider clock)
        {
            _hub = hub;
            _currentUser = currentUser;
            _audit = audit;
            _clock = clock;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        // ---------- Owner: packages ----------

        public async Task<List<AiPlanDto>> ListPlansAsync()
        {
            var now = Now;
            return await _hub.AiPlans.AsNoTracking()
                .OrderByDescending(p => p.IsActive).ThenBy(p => p.Price).ThenBy(p => p.Id)
                .Select(p => new AiPlanDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Price = p.Price,
                    QuestionsPerMonth = p.QuestionsPerMonth,
                    GradingsPerMonth = p.GradingsPerMonth,
                    IsActive = p.IsActive,
                    ActiveTeachers = _hub.AiSubscriptions.Count(s => s.PlanId == p.Id && s.StartsAt <= now && s.EndsAt > now && s.EndedEarlyAt == null),
                })
                .ToListAsync();
        }

        public async Task<Result<AiPlanDto>> CreatePlanAsync(SaveAiPlanRequest request)
        {
            var plan = new AiPlan();
            Copy(plan, request);
            _hub.AiPlans.Add(plan);
            await _hub.SaveChangesAsync();
            _audit.Add("AiPlanCreated", "AiPlan", plan.Id, new { plan.Name, plan.Price, plan.QuestionsPerMonth, plan.GradingsPerMonth });
            await _hub.SaveChangesAsync();
            return (await ListPlansAsync()).Single(p => p.Id == plan.Id);
        }

        // Changing a package does not change a month already given (the amounts were copied).
        public async Task<Result<AiPlanDto>> UpdatePlanAsync(int planId, SaveAiPlanRequest request)
        {
            var plan = await _hub.AiPlans.FirstOrDefaultAsync(p => p.Id == planId);
            if (plan is null)
                return AiErrors.PlanNotFound;
            Copy(plan, request);
            _audit.Add("AiPlanChanged", "AiPlan", plan.Id, new { plan.Name, plan.Price, plan.QuestionsPerMonth, plan.GradingsPerMonth, plan.IsActive });
            await _hub.SaveChangesAsync();
            return (await ListPlansAsync()).Single(p => p.Id == plan.Id);
        }

        private static void Copy(AiPlan plan, SaveAiPlanRequest request)
        {
            plan.Name = request.Name.Trim();
            plan.Price = request.Price;
            plan.QuestionsPerMonth = request.QuestionsPerMonth;
            plan.GradingsPerMonth = request.GradingsPerMonth;
            plan.IsActive = request.IsActive;
        }

        // ---------- Owner: teachers ----------

        public async Task<List<AiTeacherDto>> ListTeachersAsync()
        {
            var now = Now;
            var teachers = await _hub.Tenants.AsNoTracking().OrderBy(t => t.DisplayName)
                .Select(t => new { t.Id, t.DisplayName, t.Slug })
                .ToListAsync();
            var current = await CurrentQuery(now).AsNoTracking().ToListAsync();
            return teachers.Select(t => new AiTeacherDto
            {
                TenantId = t.Id,
                DisplayName = t.DisplayName,
                Slug = t.Slug,
                Current = current.Where(s => s.TenantId == t.Id).OrderByDescending(s => s.StartsAt).Select(ToDto).FirstOrDefault(),
            }).ToList();
        }

        // A5: until Paymob, the owner gives a month (a trial or a gift). A month already running is ended and replaced.
        public async Task<Result<AiTeacherDto>> ActivateAsync(int tenantId, ActivateAiPlanRequest request)
        {
            var tenant = await _hub.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId);
            if (tenant is null)
                return AiErrors.TeacherNotFound;
            var plan = await _hub.AiPlans.FirstOrDefaultAsync(p => p.Id == request.PlanId);
            if (plan is null)
                return AiErrors.PlanNotFound;
            if (!plan.IsActive)
                return AiErrors.PlanHidden;

            var now = Now;
            foreach (var running in await CurrentQuery(now).Where(s => s.TenantId == tenantId).ToListAsync())
                running.EndedEarlyAt = now;

            var month = new AiSubscription
            {
                TenantId = tenantId,
                PlanId = plan.Id,
                PlanName = plan.Name,
                Price = plan.Price,
                QuestionsLimit = plan.QuestionsPerMonth,
                GradingsLimit = plan.GradingsPerMonth,
                StartsAt = now,
                EndsAt = now.AddDays(MonthDays),
                Source = AiSubscriptionSource.Owner,
                ActivatedByAccountId = _currentUser.AccountId,
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            };
            _hub.AiSubscriptions.Add(month);
            await _hub.SaveChangesAsync();
            _audit.Add("AiPlanActivated", "Tenant", tenantId, new { plan = plan.Name, month.Id, month.Note });
            await _hub.SaveChangesAsync();
            return (await ListTeachersAsync()).Single(t => t.TenantId == tenantId);
        }

        public async Task<Result> StopAsync(int tenantId)
        {
            var now = Now;
            var running = await CurrentQuery(now).Where(s => s.TenantId == tenantId).ToListAsync();
            if (running.Count == 0)
                return AiErrors.NothingToStop;
            foreach (var month in running)
                month.EndedEarlyAt = now;
            _audit.Add("AiPlanStopped", "Tenant", tenantId);
            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        // ---------- Teacher and assistants ----------

        public async Task<AiStatusDto> GetStatusAsync()
        {
            var tenantId = _currentUser.TenantId!.Value;
            var now = Now;
            var month = await CurrentQuery(now).AsNoTracking().Where(s => s.TenantId == tenantId).OrderByDescending(s => s.StartsAt).FirstOrDefaultAsync();
            var status = new AiStatusDto { Current = month is null ? null : ToDto(month) };
            if (month is not null && _currentUser.Role == AppRoles.Teacher)
            {
                var uses = await _hub.AiUsages.AsNoTracking()
                    .Where(u => u.SubscriptionId == month.Id && !u.Refunded)
                    .GroupBy(u => new { u.AccountId, u.Account.FullName })
                    .Select(g => new AiPersonUsageDto
                    {
                        AccountId = g.Key.AccountId,
                        FullName = g.Key.FullName,
                        Questions = g.Where(u => u.Kind == AiUsageKind.GenerateQuestions).Sum(u => u.Units),
                        Gradings = g.Where(u => u.Kind != AiUsageKind.GenerateQuestions).Sum(u => u.Units),
                    })
                    .ToListAsync();
                // A15: students (chatbot answers) are shown together as one line, without names.
                var studentAccounts = await _hub.Memberships.AsNoTracking()
                    .Where(m => m.TenantId == tenantId && m.Role == MembershipRole.Student)
                    .Select(m => m.AccountId)
                    .ToListAsync();
                var students = uses.Where(u => studentAccounts.Contains(u.AccountId)).ToList();
                var people = uses.Where(u => !studentAccounts.Contains(u.AccountId)).ToList();
                if (students.Count > 0)
                    people.Add(new AiPersonUsageDto { AccountId = 0, FullName = "", IsStudents = true, Questions = students.Sum(s => s.Questions), Gradings = students.Sum(s => s.Gradings) });
                status.People = people.OrderByDescending(u => u.Questions + u.Gradings).ToList();
            }
            return status;
        }

        // Takes units from this month before calling the AI. One guarded update: it only succeeds when enough is left,
        // so two uses at the same moment can never go past the limit. Returns the use, to give it back if the AI fails.
        public async Task<Result<int>> TakeAsync(AiUsageKind kind, int units)
        {
            if (units <= 0)
                units = 1;
            var tenantId = _currentUser.TenantId!.Value;
            var now = Now;
            var month = await CurrentQuery(now).AsNoTracking().Where(s => s.TenantId == tenantId).OrderByDescending(s => s.StartsAt).FirstOrDefaultAsync();
            if (month is null)
                return AiErrors.NoPackage;

            var questions = kind == AiUsageKind.GenerateQuestions;
            var taken = questions
                ? await _hub.AiSubscriptions.Where(s => s.Id == month.Id && s.QuestionsUsed + units <= s.QuestionsLimit)
                    .ExecuteUpdateAsync(set => set.SetProperty(s => s.QuestionsUsed, s => s.QuestionsUsed + units))
                : await _hub.AiSubscriptions.Where(s => s.Id == month.Id && s.GradingsUsed + units <= s.GradingsLimit)
                    .ExecuteUpdateAsync(set => set.SetProperty(s => s.GradingsUsed, s => s.GradingsUsed + units));
            if (taken == 0)
                return questions ? AiErrors.QuestionsUsedUp : AiErrors.GradingsUsedUp;

            var use = new AiUsage { SubscriptionId = month.Id, TenantId = tenantId, AccountId = _currentUser.AccountId, Kind = kind, Units = units };
            _hub.AiUsages.Add(use);
            await _hub.SaveChangesAsync();
            return use.Id;
        }

        // The AI failed or wrote fewer questions than asked: the units come back to the month.
        public async Task GiveBackAsync(int usageId, int units)
        {
            var use = await _hub.AiUsages.FirstOrDefaultAsync(u => u.Id == usageId && !u.Refunded);
            if (use is null || units <= 0)
                return;
            units = Math.Min(units, use.Units);
            if (use.Kind == AiUsageKind.GenerateQuestions)
                await _hub.AiSubscriptions.Where(s => s.Id == use.SubscriptionId).ExecuteUpdateAsync(set => set.SetProperty(s => s.QuestionsUsed, s => Math.Max(0, s.QuestionsUsed - units)));
            else
                await _hub.AiSubscriptions.Where(s => s.Id == use.SubscriptionId).ExecuteUpdateAsync(set => set.SetProperty(s => s.GradingsUsed, s => Math.Max(0, s.GradingsUsed - units)));
            if (units == use.Units)
                use.Refunded = true;
            else
                use.Units -= units;
            await _hub.SaveChangesAsync();
        }

        // ---------- Helpers ----------

        private IQueryable<AiSubscription> CurrentQuery(DateTime now)
        {
            return _hub.AiSubscriptions.Where(s => s.StartsAt <= now && s.EndsAt > now && s.EndedEarlyAt == null);
        }

        private static AiPeriodDto ToDto(AiSubscription s) => new()
        {
            Id = s.Id,
            PlanName = s.PlanName,
            Price = s.Price,
            StartsAt = s.StartsAt,
            EndsAt = s.EndsAt,
            QuestionsLimit = s.QuestionsLimit,
            QuestionsUsed = s.QuestionsUsed,
            GradingsLimit = s.GradingsLimit,
            GradingsUsed = s.GradingsUsed,
            Source = s.Source.ToString(),
            Note = s.Note,
        };
    }
}
