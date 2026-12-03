using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Support;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers
{
    // Module 11 (docs/16: O3, O9-O12): problems of students and teachers, inside a teacher's platform.
    // No subscription is needed: a student with a code problem must be able to write.
    [Authorize(Policy = AppPolicies.TenantMember)]
    [Route("api/support")]
    public class SupportController : ApiBaseController
    {
        private readonly ISupportService _support;

        public SupportController(ISupportService support)
        {
            _support = support;
        }

        [HttpGet("mine")]
        public async Task<ActionResult<List<SupportTicketDto>>> Mine()
        {
            return Ok(await _support.MineAsync());
        }

        [HttpGet("unread")]
        public async Task<ActionResult<SupportUnreadDto>> Unread()
        {
            return Ok(await _support.UnreadAsync(false));
        }

        [Authorize(Roles = AppRoles.Staff)]
        [HttpGet("inbox")]
        public async Task<ActionResult<PaginatedResult<SupportTicketDto>>> Inbox([FromQuery] bool? closed, [FromQuery] int pageIndex = 1)
        {
            return Ok(await _support.InboxAsync(false, closed, Math.Max(pageIndex, 1)));
        }

        [Authorize(Roles = AppRoles.Student + "," + AppRoles.Teacher)]
        [HttpPost]
        public async Task<ActionResult<SupportThreadDto>> Open(OpenSupportTicketRequest request)
        {
            return HandleResult(await _support.OpenAsync(request));
        }

        [HttpGet("{ticketId:int}")]
        public async Task<ActionResult<SupportThreadDto>> Get(int ticketId)
        {
            return HandleResult(await _support.GetAsync(ticketId, false));
        }

        [HttpPost("{ticketId:int}/messages")]
        public async Task<ActionResult<SupportThreadDto>> Send(int ticketId, SendSupportMessageRequest request)
        {
            return HandleResult(await _support.SendAsync(ticketId, request, false));
        }

        [HttpPost("{ticketId:int}/close")]
        public async Task<IActionResult> Close(int ticketId)
        {
            return HandleResult(await _support.CloseAsync(ticketId, false));
        }
    }

    // The problems sent to the platform owner.
    [Authorize(Policy = AppPolicies.PlatformAdmin)]
    [Route("api/admin/support")]
    public class OwnerSupportController : ApiBaseController
    {
        private readonly ISupportService _support;

        public OwnerSupportController(ISupportService support)
        {
            _support = support;
        }

        [HttpGet("inbox")]
        public async Task<ActionResult<PaginatedResult<SupportTicketDto>>> Inbox([FromQuery] bool? closed, [FromQuery] int pageIndex = 1)
        {
            return Ok(await _support.InboxAsync(true, closed, Math.Max(pageIndex, 1)));
        }

        [HttpGet("unread")]
        public async Task<ActionResult<SupportUnreadDto>> Unread()
        {
            return Ok(await _support.UnreadAsync(true));
        }

        [HttpGet("{ticketId:int}")]
        public async Task<ActionResult<SupportThreadDto>> Get(int ticketId)
        {
            return HandleResult(await _support.GetAsync(ticketId, true));
        }

        [HttpPost("{ticketId:int}/messages")]
        public async Task<ActionResult<SupportThreadDto>> Send(int ticketId, SendSupportMessageRequest request)
        {
            return HandleResult(await _support.SendAsync(ticketId, request, true));
        }

        [HttpPost("{ticketId:int}/close")]
        public async Task<IActionResult> Close(int ticketId)
        {
            return HandleResult(await _support.CloseAsync(ticketId, true));
        }
    }
}
