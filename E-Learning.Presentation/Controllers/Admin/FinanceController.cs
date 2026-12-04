using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Admin
{
    // Owner only (docs/16): income, expenses and net per month.
    [Authorize(Policy = AppPolicies.PlatformAdmin)]
    [Route("api/admin/finance")]
    public class FinanceController : ApiBaseController
    {
        private readonly IFinanceService _finance;

        public FinanceController(IFinanceService finance)
        {
            _finance = finance;
        }

        // month = "2026-12" (default: this month in Egypt).
        [HttpGet]
        public async Task<ActionResult<FinanceDto>> Get([FromQuery] string? month)
        {
            DateOnly? first = null;
            if (!string.IsNullOrWhiteSpace(month))
            {
                if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out var parsed) || parsed.Year is < 2020 or > 2100)
                    return BadRequest();
                first = parsed;
            }
            return Ok(await _finance.GetAsync(first));
        }

        [HttpPost("expenses")]
        public async Task<ActionResult<ExpenseDto>> AddExpense(SaveExpenseRequest request)
        {
            return HandleResult(await _finance.AddExpenseAsync(request));
        }

        [HttpDelete("expenses/{expenseId:int}")]
        public async Task<IActionResult> DeleteExpense(int expenseId)
        {
            return HandleResult(await _finance.DeleteExpenseAsync(expenseId));
        }
    }
}
