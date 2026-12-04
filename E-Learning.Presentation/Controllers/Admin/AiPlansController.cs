using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Ai;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Admin
{
    // Module 6 (docs/13: A4, A5): the owner's AI packages, and turning a package on for a teacher.
    [Authorize(Policy = AppPolicies.PlatformAdmin)]
    [Route("api/admin/ai")]
    public class AiPlansController : ApiBaseController
    {
        private readonly IAiQuotaService _ai;

        public AiPlansController(IAiQuotaService ai)
        {
            _ai = ai;
        }

        [HttpGet("plans")]
        public async Task<ActionResult<List<AiPlanDto>>> Plans()
        {
            return Ok(await _ai.ListPlansAsync());
        }

        [HttpPost("plans")]
        public async Task<ActionResult<AiPlanDto>> CreatePlan(SaveAiPlanRequest request)
        {
            return HandleResult(await _ai.CreatePlanAsync(request));
        }

        [HttpPut("plans/{planId:int}")]
        public async Task<ActionResult<AiPlanDto>> UpdatePlan(int planId, SaveAiPlanRequest request)
        {
            return HandleResult(await _ai.UpdatePlanAsync(planId, request));
        }

        [HttpGet("teachers")]
        public async Task<ActionResult<List<AiTeacherDto>>> Teachers()
        {
            return Ok(await _ai.ListTeachersAsync());
        }

        [HttpPost("teachers/{tenantId:int}/activate")]
        public async Task<ActionResult<AiTeacherDto>> Activate(int tenantId, ActivateAiPlanRequest request)
        {
            return HandleResult(await _ai.ActivateAsync(tenantId, request));
        }

        [HttpPost("teachers/{tenantId:int}/stop")]
        public async Task<IActionResult> Stop(int tenantId)
        {
            return HandleResult(await _ai.StopAsync(tenantId));
        }
    }
}
