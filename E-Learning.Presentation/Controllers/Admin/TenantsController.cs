using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Teaching;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Admin
{
    // Platform team only: register and manage teachers.
    [Authorize(Policy = AppPolicies.PlatformAdmin)]
    [Route("api/admin/tenants")]
    public class TenantsController : ApiBaseController
    {
        private readonly ITenantAdminService _tenantAdminService;

        public TenantsController(ITenantAdminService tenantAdminService)
        {
            _tenantAdminService = tenantAdminService;
        }

        [HttpGet]
        public async Task<ActionResult<List<TenantDto>>> List()
        {
            return Ok(await _tenantAdminService.ListAsync());
        }

        [HttpPost]
        public async Task<ActionResult<CreateTenantResponse>> Create(CreateTenantRequest request)
        {
            var result = await _tenantAdminService.CreateAsync(request);
            return HandleResult(result);
        }

        [HttpPut("{tenantId:int}/status")]
        public async Task<IActionResult> SetStatus(int tenantId, SetTenantStatusRequest request)
        {
            var result = await _tenantAdminService.SetStatusAsync(tenantId, request.IsActive);
            return HandleResult(result);
        }

        [HttpPut("{tenantId:int}/domain")]
        public async Task<IActionResult> SetDomain(int tenantId, SetCustomDomainRequest request, [FromServices] IBrandingService branding)
        {
            return HandleResult(await branding.SetCustomDomainAsync(tenantId, request));
        }

        [HttpPut("{tenantId:int}/teacher-password")]
        public async Task<IActionResult> ResetTeacherPassword(int tenantId, ResetPasswordRequest request)
        {
            return HandleResult(await _tenantAdminService.ResetTeacherPasswordAsync(tenantId, request));
        }

        [HttpGet("{tenantId:int}/assistants")]
        public async Task<ActionResult<List<AssistantDto>>> ListAssistants(int tenantId)
        {
            return HandleResult(await _tenantAdminService.ListAssistantsAsync(tenantId));
        }

        [HttpPost("{tenantId:int}/assistants")]
        public async Task<ActionResult<CreateAssistantResponse>> CreateAssistant(int tenantId, CreateAssistantRequest request)
        {
            return HandleResult(await _tenantAdminService.CreateAssistantAsync(tenantId, request));
        }

        [HttpPut("{tenantId:int}/assistants/{assistantId:int}/password")]
        public async Task<IActionResult> ResetAssistantPassword(int tenantId, int assistantId, ResetPasswordRequest request)
        {
            return HandleResult(await _tenantAdminService.ResetAssistantPasswordAsync(tenantId, assistantId, request));
        }
    }
}
