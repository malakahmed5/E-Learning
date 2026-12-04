using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // Module 5, phase 3: online exams, staff side. Teacher, and assistants with the "Exams" permission.
    [Authorize(Roles = AppRoles.Staff)]
    [RequirePermission(AssistantPermission.Exams)]
    [Route("api/exams")]
    public class ExamsController : ApiBaseController
    {
        private readonly IExamService _exams;

        public ExamsController(IExamService exams)
        {
            _exams = exams;
        }

        [HttpGet]
        public async Task<ActionResult<List<ExamDto>>> List([FromQuery] int? groupId)
        {
            return Ok(await _exams.ListAsync(groupId));
        }

        [HttpPost]
        public async Task<ActionResult<ExamDto>> Create(CreateExamRequest request)
        {
            return HandleResult(await _exams.CreateAsync(request));
        }

        // E2: the PDF of an exam is uploaded first; its number goes into the new exam.
        [HttpPost("papers")]
        [RequestSizeLimit(21 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 21 * 1024 * 1024)]
        public async Task<ActionResult<UploadedImageDto>> UploadPaper(IFormFile file)
        {
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory);
            return HandleResult(await _exams.SavePaperAsync(file.FileName, memory.ToArray()));
        }

        [HttpGet("{examId:int}/paper")]
        public async Task<IActionResult> Paper(int examId)
        {
            return PdfOrNotFound(await _exams.GetPaperAsync(examId), Response);
        }

        internal static IActionResult PdfOrNotFound(ELearning.Shared.CommonResponses.Result<ExamPaperFile> paper, HttpResponse response)
        {
            if (paper.IsFailure)
                return new NotFoundResult();
            response.Headers.CacheControl = "private, max-age=3600";
            response.Headers["X-Content-Type-Options"] = "nosniff";
            return new FileContentResult(paper.Value.Data, "application/pdf") { FileDownloadName = paper.Value.FileName };
        }

        [HttpDelete("{examId:int}")]
        public async Task<IActionResult> Delete(int examId)
        {
            return HandleResult(await _exams.DeleteAsync(examId));
        }

        [HttpGet("{examId:int}/results")]
        public async Task<ActionResult<ExamResultsDto>> Results(int examId)
        {
            return HandleResult(await _exams.GetResultsAsync(examId));
        }

        [HttpGet("{examId:int}/honour")]
        public async Task<ActionResult<List<HonourEntryDto>>> Honour(int examId)
        {
            return HandleResult(await _exams.HonourBoardAsync(examId));
        }

        [HttpGet("attempts/{attemptId:int}")]
        public async Task<ActionResult<AttemptReviewDto>> Attempt(int attemptId)
        {
            return HandleResult(await _exams.GetAttemptAsync(attemptId));
        }

        [HttpPut("answers/{answerId:int}/grade")]
        public async Task<ActionResult<AttemptReviewDto>> Grade(int answerId, GradeAnswerRequest request)
        {
            return HandleResult(await _exams.GradeAnswerAsync(answerId, request.Points));
        }

        [HttpPost("attempts/{attemptId:int}/approve")]
        public async Task<ActionResult<AttemptReviewDto>> Approve(int attemptId)
        {
            return HandleResult(await _exams.ApproveAsync(attemptId));
        }
    }

    // Module 5, phase 3: online exams, student side.
    [Authorize(Roles = AppRoles.Student)]
    [Route("api/my/exams")]
    public class MyExamsController : ApiBaseController
    {
        private readonly IMyExamService _exams;

        public MyExamsController(IMyExamService exams)
        {
            _exams = exams;
        }

        [HttpGet]
        public async Task<ActionResult<List<MyExamItemDto>>> List()
        {
            return HandleResult(await _exams.ListAsync());
        }

        [HttpPost("{examId:int}/start")]
        public async Task<ActionResult<ExamSessionDto>> Start(int examId)
        {
            return HandleResult(await _exams.StartAsync(examId));
        }

        [HttpGet("{examId:int}/honour")]
        public async Task<ActionResult<List<HonourEntryDto>>> Honour(int examId)
        {
            return HandleResult(await _exams.HonourBoardAsync(examId));
        }

        [HttpGet("attempts/{attemptId:int}")]
        public async Task<ActionResult<ExamSessionDto>> Attempt(int attemptId)
        {
            return HandleResult(await _exams.GetAttemptAsync(attemptId));
        }

        [HttpPut("attempts/{attemptId:int}/answers/{questionId:int}")]
        public async Task<ActionResult<ExamSessionDto>> SaveAnswer(int attemptId, int questionId, SaveAnswerRequest request)
        {
            return HandleResult(await _exams.SaveAnswerAsync(attemptId, questionId, request));
        }

        [HttpPost("attempts/{attemptId:int}/submit")]
        public async Task<ActionResult<ExamSessionDto>> Submit(int attemptId)
        {
            return HandleResult(await _exams.SubmitAsync(attemptId));
        }

        [HttpPost("attempts/{attemptId:int}/page")]
        public async Task<IActionResult> Page(int attemptId, PageEventRequest request)
        {
            return HandleResult(await _exams.RecordPageEventAsync(attemptId, request.Left));
        }

        [HttpGet("attempts/{attemptId:int}/paper")]
        public async Task<IActionResult> Paper(int attemptId)
        {
            return ExamsController.PdfOrNotFound(await _exams.GetPaperAsync(attemptId), Response);
        }

        [HttpGet("attempts/{attemptId:int}/images/{imageId:int}")]
        public async Task<IActionResult> QuestionImage(int attemptId, int imageId)
        {
            return HomeworkController.FileOrNotFound(await _exams.GetQuestionImageAsync(attemptId, imageId), Response);
        }
    }
}
