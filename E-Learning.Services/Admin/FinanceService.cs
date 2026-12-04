using ELearning.Services.Abstraction;
using ELearning.Services.Options;
using ELearning.Services.Tracking;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Admin;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ELearning.Services.Admin
{
    // Module 11 (docs/16: O5-O7). A paid code is income when the student uses it, at the price of that day.
    public class FinanceService : IFinanceService
    {
        private const int MonthsShown = 12;
        private static Error ExpenseNotFound => Error.NotFound("Finance.ExpenseNotFound", "This expense was not found.");
        private static Error ExpenseDate => Error.Validation("Finance.ExpenseDate", "The date must be between 2020 and tomorrow.");

        private readonly IHubDbContext _hub;
        private readonly ICurrentUser _currentUser;
        private readonly OwnerAudit _audit;
        private readonly PlatformOptions _platform;
        private readonly TimeProvider _clock;

        public FinanceService(IHubDbContext hub, ICurrentUser currentUser, OwnerAudit audit, IOptions<PlatformOptions> platform, TimeProvider clock)
        {
            _hub = hub;
            _currentUser = currentUser;
            _audit = audit;
            _platform = platform.Value;
            _clock = clock;
        }

        public async Task<FinanceDto> GetAsync(DateOnly? month)
        {
            var today = LessonCalendar.EgyptToday(_clock);
            var shown = month ?? today;
            var first = new DateOnly(shown.Year, shown.Month, 1);
            var start = first.AddMonths(-(MonthsShown - 1));
            var end = first.AddMonths(1);
            var fee = _platform.StudentMonthlyFee;
            var startUtc = Utc(start);
            var endUtc = Utc(end);
            var firstUtc = Utc(first);

            var codes = await _hub.Codes.AsNoTracking()
                .Where(c => c.Status == CodeStatus.Used && c.Batch.Type == CodeType.Subscription30 && c.UsedAt >= startUtc && c.UsedAt < endUtc)
                .Select(c => new { c.UsedAt, c.UsedInTenantId, Price = c.UsedPrice ?? fee })
                .ToListAsync();
            var expenses = await _hub.Expenses.AsNoTracking()
                .Where(e => e.Date >= start && e.Date < end)
                .OrderByDescending(e => e.Date).ThenByDescending(e => e.Id)
                .ToListAsync();
            var teachers = await _hub.Tenants.AsNoTracking()
                .Select(t => new
                {
                    t.Id,
                    t.DisplayName,
                    Students = t.Memberships.Count(m => m.Role == MembershipRole.Student),
                    NewStudents = t.Memberships.Count(m => m.Role == MembershipRole.Student && m.CreatedAt >= firstUtc && m.CreatedAt < endUtc),
                })
                .ToListAsync();

            var result = new FinanceDto { Month = first };
            for (var m = start; m < end; m = m.AddMonths(1))
            {
                var from = Utc(m);
                var to = Utc(m.AddMonths(1));
                var next = m.AddMonths(1);
                var income = codes.Where(c => c.UsedAt >= from && c.UsedAt < to).Sum(c => c.Price);
                var spent = expenses.Where(e => e.Date >= m && e.Date < next).Sum(e => e.Amount);
                result.Months.Add(new FinanceMonthDto { Month = m, Income = income, Expenses = spent, Net = income - spent });
            }

            var thisMonth = codes.Where(c => c.UsedAt >= firstUtc).ToList();
            var last = result.Months[^1];
            result.PaidCodes = thisMonth.Count;
            result.Income = last.Income;
            result.Expenses = last.Expenses;
            result.Net = last.Net;
            result.Teachers = teachers.Select(t =>
            {
                var mine = thisMonth.Where(c => c.UsedInTenantId == t.Id).ToList();
                return new FinanceTeacherDto
                {
                    TenantId = t.Id, DisplayName = t.DisplayName, Students = t.Students, NewStudents = t.NewStudents,
                    PaidCodes = mine.Count, Income = mine.Sum(c => c.Price),
                };
            }).OrderByDescending(t => t.Income).ThenByDescending(t => t.Students).ThenBy(t => t.DisplayName).ToList();
            result.ExpenseList = expenses.Where(e => e.Date >= first)
                .Select(e => new ExpenseDto { Id = e.Id, Date = e.Date, Title = e.Title, Amount = e.Amount }).ToList();
            return result;
        }

        public async Task<Result<ExpenseDto>> AddExpenseAsync(SaveExpenseRequest request)
        {
            if (request.Date.Year < 2020 || request.Date > LessonCalendar.EgyptToday(_clock).AddDays(1))
                return ExpenseDate;
            var expense = new Expense { Date = request.Date, Title = request.Title.Trim(), Amount = request.Amount, CreatedByAccountId = _currentUser.AccountId };
            _hub.Expenses.Add(expense);
            await _hub.SaveChangesAsync();
            _audit.Add("ExpenseAdded", "Expense", expense.Id, new { expense.Title, expense.Amount, expense.Date });
            await _hub.SaveChangesAsync();
            return new ExpenseDto { Id = expense.Id, Date = expense.Date, Title = expense.Title, Amount = expense.Amount };
        }

        public async Task<Result> DeleteExpenseAsync(int expenseId)
        {
            var expense = await _hub.Expenses.FirstOrDefaultAsync(e => e.Id == expenseId);
            if (expense is null)
                return ExpenseNotFound;
            // What was deleted stays readable in the owner's log.
            _audit.Add("ExpenseDeleted", "Expense", expense.Id, new { expense.Title, expense.Amount, expense.Date });
            _hub.Expenses.Remove(expense);
            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        private static DateTime Utc(DateOnly day) => LessonCalendar.EgyptToUtc(day.ToDateTime(TimeOnly.MinValue));
    }
}
