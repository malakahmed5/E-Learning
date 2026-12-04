using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Ai;
using ELearning.Shared.DTOs.Exams;
using Microsoft.AspNetCore.Http;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // Module 6 (docs/13: A8): this month's AI package and what is left. Who used how much: teacher only.
    [Authorize(Roles = AppRoles.Staff)]
    [RequirePermission(AssistantPermission.Exams)]
    [Route("api/ai")]
    public class AiController : ApiBaseController
    {
        private readonly IAiQuotaService _ai;
        private readonly IAiTeachingService _teaching;
        private readonly IChatService _chat;

        public AiController(IAiQuotaService ai, IAiTeachingService teaching, IChatService chat)
        {
            _ai = ai;
            _teaching = teaching;
            _chat = chat;
        }

        [HttpGet("status")]
        public async Task<ActionResult<AiStatusDto>> Status()
        {
            return Ok(await _ai.GetStatusAsync());
        }

        // A9: the AI writes questions; nothing is saved until the teacher keeps some (POST /api/questions/import).
        [HttpPost("questions/generate")]
        public async Task<ActionResult<ImportPreviewDto>> Generate(GenerateQuestionsRequest request)
        {
            return HandleResult(await _teaching.GenerateAsync(request));
        }

        // A10: a suggested grade with its reason, stored next to the answer. A person still grades and approves.
        [HttpPost("suggest/homework/{answerId:int}")]
        public async Task<ActionResult<AiSuggestionDto>> SuggestHomework(int answerId)
        {
            return HandleResult(await _teaching.SuggestHomeworkAsync(answerId));
        }

        [HttpPost("suggest/exam/{answerId:int}")]
        public async Task<ActionResult<AiSuggestionDto>> SuggestExam(int answerId)
        {
            return HandleResult(await _teaching.SuggestExamAsync(answerId));
        }

        // ---------- The teacher's helper chat (A11) ----------

        [HttpGet("chat")]
        public async Task<ActionResult<ChatHomeDto>> ChatHome()
        {
            return HandleResult(await _chat.HomeAsync());
        }

        [HttpPost("chat/threads")]
        public async Task<ActionResult<ChatThreadDto>> StartChat(StartChatRequest request)
        {
            return HandleResult(await _chat.StartAsync(request));
        }

        [HttpGet("chat/threads/{threadId:int}")]
        public async Task<ActionResult<ChatThreadDto>> ChatThread(int threadId)
        {
            return HandleResult(await _chat.GetAsync(threadId));
        }

        [HttpPost("chat/threads/{threadId:int}/messages")]
        public async Task<ActionResult<ChatThreadDto>> SendChat(int threadId, SendChatRequest request)
        {
            return HandleResult(await _chat.SendAsync(threadId, request));
        }

        // A13: the students' daily limit. Teacher only.
        [HttpGet("chat/settings")]
        public async Task<ActionResult<ChatSettingsDto>> ChatSettings()
        {
            return Ok(await _chat.GetSettingsAsync());
        }

        [HttpPut("chat/settings")]
        [Authorize(Roles = AppRoles.Teacher)]
        public async Task<ActionResult<ChatSettingsDto>> SetChatSettings(ChatSettingsDto request)
        {
            return HandleResult(await _chat.SetSettingsAsync(request));
        }

        // The teacher's material for a chapter (one PDF; uploading again replaces it).
        [HttpGet("chapters/{chapterId:int}/material")]
        public async Task<ActionResult<ChapterMaterialDto>> Material(int chapterId)
        {
            return HandleResult(await _teaching.GetMaterialInfoAsync(chapterId));
        }

        [HttpPost("chapters/{chapterId:int}/material")]
        [RequestSizeLimit(21 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 21 * 1024 * 1024)]
        public async Task<ActionResult<ChapterMaterialDto>> UploadMaterial(int chapterId, IFormFile file)
        {
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory);
            return HandleResult(await _teaching.SaveMaterialAsync(chapterId, file.FileName, memory.ToArray()));
        }

        [HttpGet("chapters/{chapterId:int}/material/file")]
        public async Task<IActionResult> MaterialFile(int chapterId)
        {
            return ExamsController.PdfOrNotFound(await _teaching.GetMaterialFileAsync(chapterId), Response);
        }

        [HttpDelete("chapters/{chapterId:int}/material")]
        public async Task<IActionResult> DeleteMaterial(int chapterId)
        {
            return HandleResult(await _teaching.DeleteMaterialAsync(chapterId));
        }
    }
}
