using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Codes;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // The teacher's own codes to sell. Teacher, and assistants with the "Codes" permission.
    [Authorize(Roles = AppRoles.Staff)]
    [RequirePermission(AssistantPermission.Codes)]
    [Route("api/codes")]
    public class TeacherCodesController : ApiBaseController
    {
        private readonly ITeacherCodesService _codes;

        public TeacherCodesController(ITeacherCodesService codes)
        {
            _codes = codes;
        }

        [HttpGet]
        public async Task<ActionResult<PaginatedResult<CodeDto>>> List([FromQuery] CodeQuery query)
        {
            return Ok(await _codes.ListAsync(query));
        }

        [HttpGet("stats")]
        public async Task<ActionResult<TeacherCodeStatsDto>> Stats()
        {
            return Ok(await _codes.GetStatsAsync());
        }

        [HttpPost("{codeId:int}/hand-out")]
        public async Task<IActionResult> HandOut(int codeId, HandOutCodeRequest request)
        {
            return HandleResult(await _codes.HandOutAsync(codeId, request));
        }

        [HttpPost("{codeId:int}/send-email")]
        public async Task<IActionResult> SendByEmail(int codeId, SendCodeEmailRequest request)
        {
            return HandleResult(await _codes.SendByEmailAsync(codeId, request));
        }
    }
}
