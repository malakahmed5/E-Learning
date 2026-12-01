using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Ai;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // Module 6 (docs/13: A11–A15): the student's chatbot. Only the student's own conversations.
    [Authorize(Roles = AppRoles.Student)]
    [Route("api/my/chat")]
    public class MyChatController : ApiBaseController
    {
        private readonly IChatService _chat;

        public MyChatController(IChatService chat)
        {
            _chat = chat;
        }

        [HttpGet]
        public async Task<ActionResult<ChatHomeDto>> Home()
        {
            return HandleResult(await _chat.HomeAsync());
        }

        [HttpPost("threads")]
        public async Task<ActionResult<ChatThreadDto>> Start(StartChatRequest request)
        {
            return HandleResult(await _chat.StartAsync(request));
        }

        [HttpGet("threads/{threadId:int}")]
        public async Task<ActionResult<ChatThreadDto>> Thread(int threadId)
        {
            return HandleResult(await _chat.GetAsync(threadId));
        }

        [HttpPost("threads/{threadId:int}/messages")]
        public async Task<ActionResult<ChatThreadDto>> Send(int threadId, SendChatRequest request)
        {
            return HandleResult(await _chat.SendAsync(threadId, request));
        }
    }
}
