using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Alerts;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // Teacher and assistants: the alerts bell.
    [Authorize(Roles = AppRoles.Staff)]
    [RequirePermission(AssistantPermission.Students)]
    [Route("api/alerts")]
    public class AlertsController : ApiBaseController
    {
        private readonly IStaffAlertService _alerts;

        public AlertsController(IStaffAlertService alerts)
        {
            _alerts = alerts;
        }

        [HttpGet]
        public async Task<ActionResult<List<StaffAlertDto>>> ListOpen()
        {
            return Ok(await _alerts.ListOpenAsync());
        }

        [HttpPost("{alertId:int}/resolve")]
        public async Task<IActionResult> Resolve(int alertId)
        {
            return HandleResult(await _alerts.ResolveAsync(alertId));
        }
    }
}
