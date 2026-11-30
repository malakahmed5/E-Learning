using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Tracking;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // Teacher and assistants: the monthly board (attendance, monthly fee, custom columns).
    // Students are refused here by the role check.
    [Authorize(Roles = AppRoles.Staff)]
    [Route("api/board")]
    public class BoardController : ApiBaseController
    {
        private readonly ITrackingBoardService _boardService;

        public BoardController(ITrackingBoardService boardService)
        {
            _boardService = boardService;
        }

        [HttpGet]
        [RequirePermission(AssistantPermission.Attendance, AssistantPermission.Payments, AssistantPermission.ExtraColumns)]
        public async Task<ActionResult<BoardDto>> Get([FromQuery] BoardQuery query)
        {
            return HandleResult(await _boardService.GetBoardAsync(query));
        }

        [HttpPut("attendance")]
        [RequirePermission(AssistantPermission.Attendance)]
        public async Task<IActionResult> SetAttendance(SetAttendanceRequest request)
        {
            return HandleResult(await _boardService.SetAttendanceAsync(request));
        }

        [HttpPost("attendance/close-lesson")]
        [RequirePermission(AssistantPermission.Attendance)]
        public async Task<ActionResult<CloseLessonResponse>> CloseLesson(CloseLessonRequest request)
        {
            return HandleResult(await _boardService.CloseLessonAsync(request));
        }

        [HttpPut("payments")]
        [RequirePermission(AssistantPermission.Payments)]
        public async Task<IActionResult> SetPayment(SetPaymentRequest request)
        {
            return HandleResult(await _boardService.SetPaymentAsync(request));
        }

        [HttpPut("lesson-payments")]
        [RequirePermission(AssistantPermission.Payments)]
        public async Task<IActionResult> SetLessonPayment(SetLessonPaymentRequest request)
        {
            return HandleResult(await _boardService.SetLessonPaymentAsync(request));
        }

        [HttpPost("make-ups")]
        [RequirePermission(AssistantPermission.Attendance)]
        public async Task<IActionResult> AddMakeUp(MakeUpRequest request)
        {
            return HandleResult(await _boardService.AddMakeUpAsync(request));
        }

        [HttpDelete("make-ups")]
        [RequirePermission(AssistantPermission.Attendance)]
        public async Task<IActionResult> RemoveMakeUp([FromQuery] int studentId, [FromQuery] DateOnly date)
        {
            return HandleResult(await _boardService.RemoveMakeUpAsync(studentId, date));
        }

        [HttpGet("make-up-candidates")]
        [RequirePermission(AssistantPermission.Attendance)]
        public async Task<ActionResult<List<MakeUpCandidateDto>>> MakeUpCandidates([FromQuery] int groupId, [FromQuery] string? search)
        {
            return HandleResult(await _boardService.ListMakeUpCandidatesAsync(groupId, search));
        }

        [HttpPost("scan")]
        [RequirePermission(AssistantPermission.Attendance)]
        public async Task<ActionResult<ScanResultDto>> Scan(ScanCardRequest request)
        {
            return HandleResult(await _boardService.ScanAsync(request));
        }

        // Printing cards belongs to whoever handles students or attendance.
        [HttpGet("cards")]
        [RequirePermission(AssistantPermission.Students, AssistantPermission.Attendance)]
        public async Task<ActionResult<List<StudentCardDto>>> Cards([FromQuery] int groupId)
        {
            return HandleResult(await _boardService.ListCardsAsync(groupId));
        }

        [HttpPut("marks")]
        [RequirePermission(AssistantPermission.ExtraColumns)]
        public async Task<IActionResult> SetMark(SetMarkRequest request)
        {
            return HandleResult(await _boardService.SetMarkAsync(request));
        }
    }

    // Teacher and assistants: the custom columns of the board. Both may add them (features PDF).
    [Authorize(Roles = AppRoles.Staff)]
    [Route("api/tracking-columns")]
    public class TrackingColumnsController : ApiBaseController
    {
        private readonly ITrackingColumnService _columnService;

        public TrackingColumnsController(ITrackingColumnService columnService)
        {
            _columnService = columnService;
        }

        [HttpGet]
        [RequirePermission(AssistantPermission.Attendance, AssistantPermission.Payments, AssistantPermission.ExtraColumns)]
        public async Task<ActionResult<List<TrackingColumnDto>>> List([FromQuery] bool includeArchived = false)
        {
            return Ok(await _columnService.ListAsync(includeArchived));
        }

        [HttpPost]
        [RequirePermission(AssistantPermission.ExtraColumns)]
        public async Task<ActionResult<TrackingColumnDto>> Create(SaveTrackingColumnRequest request)
        {
            return HandleResult(await _columnService.CreateAsync(request));
        }

        [HttpPut("{columnId:int}")]
        [RequirePermission(AssistantPermission.ExtraColumns)]
        public async Task<ActionResult<TrackingColumnDto>> Update(int columnId, SaveTrackingColumnRequest request)
        {
            return HandleResult(await _columnService.UpdateAsync(columnId, request));
        }

        [HttpPut("{columnId:int}/archive")]
        [RequirePermission(AssistantPermission.ExtraColumns)]
        public async Task<IActionResult> SetArchived(int columnId, SetArchivedRequest request)
        {
            return HandleResult(await _columnService.SetArchivedAsync(columnId, request.IsArchived));
        }
    }
}
