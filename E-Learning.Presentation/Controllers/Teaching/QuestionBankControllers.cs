using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // Module 5: the teacher's chapters and topics. Teacher, and assistants with the "Exams" permission.
    [Authorize(Roles = AppRoles.Staff)]
    [RequirePermission(AssistantPermission.Exams)]
    [Route("api/chapters")]
    public class ChaptersController : ApiBaseController
    {
        private readonly ICurriculumService _curriculum;

        public ChaptersController(ICurriculumService curriculum)
        {
            _curriculum = curriculum;
        }

        [HttpGet]
        public async Task<ActionResult<List<ChapterDto>>> List([FromQuery] int gradeLevel, [FromQuery] bool includeArchived = false)
        {
            if (gradeLevel is < 1 or > 6)
                return BadRequest();
            return Ok(await _curriculum.ListAsync(gradeLevel, includeArchived));
        }

        [HttpPost]
        public async Task<ActionResult<ChapterDto>> Create(CreateChapterRequest request)
        {
            return HandleResult(await _curriculum.CreateChapterAsync(request));
        }

        [HttpPut("{chapterId:int}")]
        public async Task<ActionResult<ChapterDto>> Rename(int chapterId, RenameRequest request)
        {
            return HandleResult(await _curriculum.RenameChapterAsync(chapterId, request));
        }

        [HttpPut("{chapterId:int}/move")]
        public async Task<IActionResult> Move(int chapterId, MoveRequest request)
        {
            return HandleResult(await _curriculum.MoveChapterAsync(chapterId, request.Direction));
        }

        [HttpPut("{chapterId:int}/archive")]
        public async Task<IActionResult> SetArchived(int chapterId, SetArchivedRequest request)
        {
            return HandleResult(await _curriculum.SetChapterArchivedAsync(chapterId, request.IsArchived));
        }

        [HttpPost("{chapterId:int}/topics")]
        public async Task<ActionResult<ChapterDto>> AddTopic(int chapterId, SaveTopicRequest request)
        {
            return HandleResult(await _curriculum.AddTopicAsync(chapterId, request));
        }
    }

    [Authorize(Roles = AppRoles.Staff)]
    [RequirePermission(AssistantPermission.Exams)]
    [Route("api/topics")]
    public class TopicsController : ApiBaseController
    {
        private readonly ICurriculumService _curriculum;

        public TopicsController(ICurriculumService curriculum)
        {
            _curriculum = curriculum;
        }

        [HttpPut("{topicId:int}")]
        public async Task<ActionResult<ChapterDto>> Rename(int topicId, SaveTopicRequest request)
        {
            return HandleResult(await _curriculum.RenameTopicAsync(topicId, request));
        }

        [HttpPut("{topicId:int}/move")]
        public async Task<IActionResult> Move(int topicId, MoveRequest request)
        {
            return HandleResult(await _curriculum.MoveTopicAsync(topicId, request.Direction));
        }

        [HttpPut("{topicId:int}/archive")]
        public async Task<IActionResult> SetArchived(int topicId, SetArchivedRequest request)
        {
            return HandleResult(await _curriculum.SetTopicArchivedAsync(topicId, request.IsArchived));
        }
    }

    // Module 5: the question bank.
    [Authorize(Roles = AppRoles.Staff)]
    [RequirePermission(AssistantPermission.Exams)]
    [Route("api/questions")]
    public class QuestionsController : ApiBaseController
    {
        private readonly IQuestionBankService _bank;

        public QuestionsController(IQuestionBankService bank)
        {
            _bank = bank;
        }

        [HttpGet]
        public async Task<ActionResult<PaginatedResult<QuestionDto>>> List([FromQuery] QuestionQuery query)
        {
            return Ok(await _bank.ListAsync(query));
        }

        [HttpGet("{questionId:int}")]
        public async Task<ActionResult<QuestionDto>> Get(int questionId)
        {
            return HandleResult(await _bank.GetAsync(questionId));
        }

        [HttpPost]
        public async Task<ActionResult<QuestionDto>> Create(SaveQuestionRequest request)
        {
            return HandleResult(await _bank.CreateAsync(request));
        }

        [HttpPut("{questionId:int}")]
        public async Task<ActionResult<QuestionDto>> Update(int questionId, SaveQuestionRequest request)
        {
            return HandleResult(await _bank.UpdateAsync(questionId, request));
        }

        [HttpPut("{questionId:int}/archive")]
        public async Task<IActionResult> SetArchived(int questionId, SetArchivedRequest request)
        {
            return HandleResult(await _bank.SetArchivedAsync(questionId, request.IsArchived));
        }

        // E2: a ready file to fill in: Excel (one question per row) or Word (questions one after the other).
        [HttpGet("import/template")]
        public IActionResult ImportTemplate([FromQuery] string format = "xlsx")
        {
            return format == "docx"
                ? File(_bank.ImportTemplate(true), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "questions-template.docx")
                : File(_bank.ImportTemplate(false), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "questions-template.xlsx");
        }

        [HttpPost("import/preview")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<ActionResult<ImportPreviewDto>> PreviewImport(IFormFile file, [FromForm] int chapterId, [FromForm] Difficulty difficulty = Difficulty.Medium, [FromForm] int points = 1)
        {
            if (!Enum.IsDefined(difficulty))
                difficulty = Difficulty.Medium;
            points = Math.Clamp(points, 1, 100);
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory);
            return HandleResult(await _bank.PreviewImportAsync(chapterId, difficulty, points, file.FileName, memory.ToArray()));
        }

        [HttpPost("import")]
        public async Task<ActionResult<ImportResultDto>> Import(ImportQuestionsRequest request)
        {
            return HandleResult(await _bank.ImportAsync(request));
        }

        [HttpPost("images")]
        [RequestSizeLimit(2 * 1024 * 1024)]
        public async Task<ActionResult<UploadedImageDto>> UploadImage(IFormFile file)
        {
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory);
            return HandleResult(await _bank.SaveImageAsync(memory.ToArray()));
        }

        // The website loads it with the login token and shows it (an <img> address alone could not carry the token).
        [HttpGet("images/{imageId:int}")]
        public async Task<IActionResult> Image(int imageId)
        {
            var image = await _bank.GetImageAsync(imageId);
            if (image.IsFailure)
                return NotFound();

            Response.Headers.CacheControl = "private, max-age=86400";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(image.Value.Data, image.Value.ContentType);
        }
    }
}
