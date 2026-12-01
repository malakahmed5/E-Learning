using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Messaging;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // Module 8 (docs/15): the teacher's WhatsApp settings, this month's package and the message log. Teacher only.
    [Authorize(Roles = AppRoles.Teacher)]
    [Route("api/whatsapp")]
    public class WhatsAppController : ApiBaseController
    {
        private readonly IWhatsAppService _whatsApp;

        public WhatsAppController(IWhatsAppService whatsApp)
        {
            _whatsApp = whatsApp;
        }

        [HttpGet]
        public async Task<ActionResult<WhatsAppStatusDto>> Status()
        {
            return Ok(await _whatsApp.StatusAsync());
        }

        [HttpPut("settings")]
        public async Task<ActionResult<WhatsAppSettingsDto>> Settings(WhatsAppSettingsDto request)
        {
            return Ok(await _whatsApp.SaveSettingsAsync(request));
        }

        // kind / status: optional filters ("Absence", "NoPackage"...).
        [HttpGet("messages")]
        public async Task<ActionResult<PaginatedResult<ParentMessageDto>>> Messages([FromQuery] string? kind, [FromQuery] string? status, [FromQuery] int pageIndex = 1)
        {
            return Ok(await _whatsApp.MessagesAsync(kind, status, Math.Max(pageIndex, 1)));
        }
    }

    // Module 8 (docs/15: W3–W5): the owner's WhatsApp packages.
    [Authorize(Policy = AppPolicies.PlatformAdmin)]
    [Route("api/admin/whatsapp")]
    public class WhatsAppPlansController : ApiBaseController
    {
        private readonly IMessagePackageService _packages;

        public WhatsAppPlansController(IMessagePackageService packages)
        {
            _packages = packages;
        }

        [HttpGet("plans")]
        public async Task<ActionResult<List<MessagePlanDto>>> Plans()
        {
            return Ok(await _packages.ListPlansAsync());
        }

        [HttpPost("plans")]
        public async Task<ActionResult<MessagePlanDto>> CreatePlan(SaveMessagePlanRequest request)
        {
            return HandleResult(await _packages.SavePlanAsync(null, request));
        }

        [HttpPut("plans/{planId:int}")]
        public async Task<ActionResult<MessagePlanDto>> UpdatePlan(int planId, SaveMessagePlanRequest request)
        {
            return HandleResult(await _packages.SavePlanAsync(planId, request));
        }

        [HttpGet("teachers")]
        public async Task<ActionResult<List<MessageTeacherDto>>> Teachers()
        {
            return Ok(await _packages.ListTeachersAsync());
        }

        [HttpPost("teachers/{tenantId:int}/activate")]
        public async Task<ActionResult<MessageTeacherDto>> Activate(int tenantId, ActivateMessagePlanRequest request)
        {
            return HandleResult(await _packages.ActivateAsync(tenantId, request));
        }

        [HttpPost("teachers/{tenantId:int}/stop")]
        public async Task<IActionResult> Stop(int tenantId)
        {
            return HandleResult(await _packages.StopAsync(tenantId));
        }
    }
}
