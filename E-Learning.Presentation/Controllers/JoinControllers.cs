using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Join;
using ELearning.Shared.DTOs.Teaching;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ELearning.Presentation.Controllers
{
    // Public: the sign-up form on the teacher's link. Rate limited like the login endpoints.
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [Route("api/public/teachers/{slug}")]
    public class PublicJoinController : ApiBaseController
    {
        private readonly IJoinRequestService _join;

        public PublicJoinController(IJoinRequestService join)
        {
            _join = join;
        }

        [HttpGet("groups")]
        public async Task<ActionResult<List<PublicGroupDto>>> Groups(string slug)
        {
            return HandleResult(await _join.ListPublicGroupsAsync(slug));
        }

        [HttpPost("join")]
        public async Task<IActionResult> Join(string slug, JoinRequestForm form)
        {
            return HandleResult(await _join.SubmitAsync(slug, form));
        }
    }

    // Staff who handle students: the waiting sign-ups.
    [Authorize(Roles = AppRoles.Staff)]
    [RequirePermission(AssistantPermission.Students)]
    [Route("api/join-requests")]
    public class JoinRequestsController : ApiBaseController
    {
        private readonly IJoinRequestReviewService _review;

        public JoinRequestsController(IJoinRequestReviewService review)
        {
            _review = review;
        }

        [HttpGet]
        public async Task<ActionResult<List<JoinRequestDto>>> ListPending()
        {
            return Ok(await _review.ListPendingAsync());
        }

        [HttpPost("{requestId:int}/approve")]
        public async Task<ActionResult<StudentDto>> Approve(int requestId, ApproveJoinRequest approve)
        {
            return HandleResult(await _review.ApproveAsync(requestId, approve));
        }

        [HttpPost("{requestId:int}/reject")]
        public async Task<IActionResult> Reject(int requestId)
        {
            return HandleResult(await _review.RejectAsync(requestId));
        }
    }
}
