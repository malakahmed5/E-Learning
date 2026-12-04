using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Tracking;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // The teacher's settings. Staff can read them (the board needs the payment mode); only the teacher changes them.
    [Authorize(Roles = AppRoles.Staff)]
    [Route("api/settings")]
    public class SettingsController : ApiBaseController
    {
        private readonly ITeacherSettingsService _settings;

        public SettingsController(ITeacherSettingsService settings)
        {
            _settings = settings;
        }

        [HttpGet]
        public async Task<ActionResult<TeacherSettingsDto>> Get()
        {
            return Ok(await _settings.GetAsync());
        }

        [HttpPut("payment-mode")]
        [Authorize(Roles = AppRoles.Teacher)]
        public async Task<IActionResult> SetPaymentMode(SetPaymentModeRequest request)
        {
            return HandleResult(await _settings.SetPaymentModeAsync(request));
        }
    }
}
