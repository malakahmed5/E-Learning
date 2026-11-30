using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers
{
    // Teacher only: the public profile on the teacher's own link.
    [Authorize(Roles = AppRoles.Teacher)]
    [Route("api/branding")]
    public class BrandingController : ApiBaseController
    {
        private readonly IBrandingService _branding;

        public BrandingController(IBrandingService branding)
        {
            _branding = branding;
        }

        [HttpGet]
        public async Task<ActionResult<TeacherProfileDto>> Get()
        {
            return Ok(await _branding.GetMineAsync());
        }

        [HttpPut]
        public async Task<ActionResult<TeacherProfileDto>> Save(SaveTeacherProfileRequest request)
        {
            return Ok(await _branding.SaveMineAsync(request));
        }

        // kind = logo or photo. The file is sent as form data ("file").
        [HttpPut("images/{kind}")]
        [RequestSizeLimit(2 * 1024 * 1024)]
        public async Task<ActionResult<TeacherProfileDto>> SaveImage(string kind, IFormFile file)
        {
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory);
            return HandleResult(await _branding.SaveImageAsync(kind, memory.ToArray()));
        }

        [HttpDelete("images/{kind}")]
        public async Task<ActionResult<TeacherProfileDto>> RemoveImage(string kind)
        {
            return HandleResult(await _branding.RemoveImageAsync(kind));
        }
    }

    // Public: the teacher's pictures, and finding the teacher of a custom domain.
    [AllowAnonymous]
    public class PublicBrandingController : ApiBaseController
    {
        private readonly IBrandingService _branding;

        public PublicBrandingController(IBrandingService branding)
        {
            _branding = branding;
        }

        [HttpGet("/api/public/teachers/{slug}/images/{kind}")]
        public async Task<IActionResult> Image(string slug, string kind)
        {
            var image = await _branding.GetImageAsync(slug, kind);
            if (image.IsFailure)
                return NotFound();

            // The address changes when the picture changes, so it can be kept for a long time.
            Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(image.Value.Data, image.Value.ContentType);
        }

        [HttpGet("/api/auth/tenants/by-domain")]
        public async Task<ActionResult<TenantBrandingDto>> ByDomain([FromQuery] string host)
        {
            return HandleResult(await _branding.FindByDomainAsync(host));
        }
    }
}
