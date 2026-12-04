using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Admin
{
    // Owner only: the dashboard with numbers, teachers and security.
    [Authorize(Policy = AppPolicies.PlatformAdmin)]
    [Route("api/admin/dashboard")]
    public class DashboardController : ApiBaseController
    {
        private readonly IOwnerDashboardService _dashboard;
        private readonly IOwnerTeacherService _teachers;

        public DashboardController(IOwnerDashboardService dashboard, IOwnerTeacherService teachers)
        {
            _dashboard = dashboard;
            _teachers = teachers;
        }

        [HttpGet]
        public async Task<ActionResult<DashboardOverviewDto>> Overview()
        {
            return Ok(await _dashboard.GetOverviewAsync());
        }

        [HttpGet("teachers")]
        public async Task<ActionResult<List<DashboardTeacherDto>>> Teachers()
        {
            return Ok(await _dashboard.ListTeachersAsync());
        }

        [HttpGet("teachers/{tenantId:int}")]
        public async Task<ActionResult<OwnerTeacherDto>> Teacher(int tenantId)
        {
            return HandleResult(await _teachers.GetAsync(tenantId));
        }

        [HttpGet("growth")]
        public async Task<ActionResult<OwnerGrowthDto>> Growth()
        {
            return Ok(await _teachers.GrowthAsync());
        }

        [HttpGet("security")]
        public async Task<ActionResult<DashboardSecurityDto>> Security()
        {
            return Ok(await _dashboard.GetSecurityAsync());
        }

        [HttpPost("accounts/{accountId:int}/unlock")]
        public async Task<IActionResult> Unlock(int accountId)
        {
            return HandleResult(await _dashboard.UnlockAccountAsync(accountId));
        }

        [HttpPost("accounts/{accountId:int}/clear-device")]
        public async Task<IActionResult> ClearDevice(int accountId)
        {
            return HandleResult(await _dashboard.ClearDeviceAsync(accountId));
        }
    }
}
