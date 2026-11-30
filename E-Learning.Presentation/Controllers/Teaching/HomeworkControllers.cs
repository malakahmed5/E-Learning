using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // Module 5, phase 2: homework, staff side. Teacher, and assistants with the "Exams" permission.
    [Authorize(Roles = AppRoles.Staff)]
    [RequirePermission(AssistantPermission.Exams)]
    [Route("api/homework")]
    public class HomeworkController : ApiBaseController
    {
        private readonly IHomeworkService _homework;

        public HomeworkController(IHomeworkService homework)
        {
            _homework = homework;
        }

        [HttpGet]
        public async Task<ActionResult<List<HomeworkDto>>> List([FromQuery] int? groupId)
        {
            return Ok(await _homework.ListAsync(groupId));
        }

        [HttpPost]
        public async Task<ActionResult<HomeworkDetailDto>> Create(CreateHomeworkRequest request)
        {
            return HandleResult(await _homework.CreateAsync(request));
        }

        [HttpGet("{homeworkId:int}")]
        public async Task<ActionResult<HomeworkDetailDto>> Get(int homeworkId)
        {
            return HandleResult(await _homework.GetAsync(homeworkId));
        }

        [HttpDelete("{homeworkId:int}")]
        public async Task<IActionResult> Delete(int homeworkId)
        {
            return HandleResult(await _homework.DeleteAsync(homeworkId));
        }

        [HttpGet("targets/{targetId:int}/submissions")]
        public async Task<ActionResult<TargetSubmissionsDto>> Submissions(int targetId)
        {
            return HandleResult(await _homework.GetSubmissionsAsync(targetId));
        }

        [HttpGet("submissions/{submissionId:int}")]
        public async Task<ActionResult<SubmissionReviewDto>> Submission(int submissionId)
        {
            return HandleResult(await _homework.GetSubmissionAsync(submissionId));
        }

        [HttpPut("answers/{answerId:int}/grade")]
        public async Task<ActionResult<SubmissionReviewDto>> Grade(int answerId, GradeAnswerRequest request)
        {
            return HandleResult(await _homework.GradeAnswerAsync(answerId, request.Points));
        }

        [HttpPost("submissions/{submissionId:int}/approve")]
        public async Task<ActionResult<SubmissionReviewDto>> Approve(int submissionId)
        {
            return HandleResult(await _homework.ApproveAsync(submissionId));
        }

        [HttpGet("photos/{photoId:int}")]
        public async Task<IActionResult> Photo(int photoId)
        {
            return FileOrNotFound(await _homework.GetPhotoAsync(photoId), Response);
        }

        // E14: a new deadline for one student who missed the homework.
        [HttpPost("targets/{targetId:int}/students/{studentId:int}/reopen")]
        public async Task<ActionResult<TargetSubmissionsDto>> Reopen(int targetId, int studentId, ReopenRequest request)
        {
            return HandleResult(await _homework.ReopenAsync(targetId, studentId, request.Hours));
        }

        // E7/E14: the student starts the quiz again with all the tries.
        [HttpPost("submissions/{submissionId:int}/quiz/reset")]
        public async Task<ActionResult<TargetSubmissionsDto>> ResetQuiz(int submissionId)
        {
            return HandleResult(await _homework.ResetQuizAsync(submissionId));
        }

        internal static IActionResult FileOrNotFound(ELearning.Shared.CommonResponses.Result<QuestionImageFile> file, HttpResponse response)
        {
            if (file.IsFailure)
                return new NotFoundResult();
            response.Headers.CacheControl = "private, max-age=86400";
            response.Headers["X-Content-Type-Options"] = "nosniff";
            return new FileContentResult(file.Value.Data, file.Value.ContentType);
        }
    }

    // Module 5, phase 2: homework, student side.
    [Authorize(Roles = AppRoles.Student)]
    [Route("api/my/homework")]
    public class MyHomeworkController : ApiBaseController
    {
        private readonly IMyHomeworkService _homework;

        public MyHomeworkController(IMyHomeworkService homework)
        {
            _homework = homework;
        }

        [HttpGet]
        public async Task<ActionResult<List<MyHomeworkItemDto>>> List()
        {
            return HandleResult(await _homework.ListAsync());
        }

        [HttpGet("{targetId:int}")]
        public async Task<ActionResult<MyHomeworkDto>> Get(int targetId)
        {
            return HandleResult(await _homework.GetAsync(targetId));
        }

        [HttpPut("{targetId:int}/answers/{questionId:int}")]
        public async Task<ActionResult<MyHomeworkDto>> SaveAnswer(int targetId, int questionId, SaveAnswerRequest request)
        {
            return HandleResult(await _homework.SaveAnswerAsync(targetId, questionId, request));
        }

        [HttpPost("{targetId:int}/submit")]
        public async Task<ActionResult<MyHomeworkDto>> Submit(int targetId)
        {
            return HandleResult(await _homework.SubmitAsync(targetId));
        }

        [HttpPost("photos")]
        [RequestSizeLimit(5 * 1024 * 1024)]
        public async Task<ActionResult<UploadedImageDto>> UploadPhoto(IFormFile file)
        {
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory);
            return HandleResult(await _homework.SavePhotoAsync(memory.ToArray()));
        }

        [HttpGet("photos/{photoId:int}")]
        public async Task<IActionResult> Photo(int photoId)
        {
            return HomeworkController.FileOrNotFound(await _homework.GetPhotoAsync(photoId), Response);
        }

        [HttpPost("{targetId:int}/quiz")]
        public async Task<ActionResult<QuizDto>> StartQuiz(int targetId)
        {
            return HandleResult(await _homework.StartQuizAsync(targetId));
        }

        [HttpPost("{targetId:int}/quiz/{attemptId:int}/finish")]
        public async Task<ActionResult<QuizResultDto>> FinishQuiz(int targetId, int attemptId, FinishQuizRequest request)
        {
            return HandleResult(await _homework.FinishQuizAsync(targetId, attemptId, request));
        }

        [HttpGet("{targetId:int}/images/{imageId:int}")]
        public async Task<IActionResult> QuestionImage(int targetId, int imageId)
        {
            return HomeworkController.FileOrNotFound(await _homework.GetQuestionImageAsync(targetId, imageId), Response);
        }
    }
}
