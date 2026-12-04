using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Tracking;

namespace ELearning.Services.Abstraction
{
    // The monthly board: attendance, the teacher's monthly fee, and custom columns, one group at a time.
    // Teacher and assistants. Every change an assistant makes is written to the activity log.
    public interface ITrackingBoardService
    {
        Task<Result<BoardDto>> GetBoardAsync(BoardQuery query);

        Task<Result> SetAttendanceAsync(SetAttendanceRequest request);

        // Marks every student of the group who has no mark on that date as Absent.
        Task<Result<CloseLessonResponse>> CloseLessonAsync(CloseLessonRequest request);

        Task<Result> SetPaymentAsync(SetPaymentRequest request);
        Task<Result> SetMarkAsync(SetMarkRequest request);

        // Teachers paid per lesson.
        Task<Result> SetLessonPaymentAsync(SetLessonPaymentRequest request);

        // Make-up lessons in another group of the same grade.
        Task<Result> AddMakeUpAsync(MakeUpRequest request);
        Task<Result> RemoveMakeUpAsync(int studentId, DateOnly date);
        Task<Result<List<MakeUpCandidateDto>>> ListMakeUpCandidatesAsync(int groupId, string? search);

        // QR cards.
        Task<Result<ScanResultDto>> ScanAsync(ScanCardRequest request);
        Task<Result<List<StudentCardDto>>> ListCardsAsync(int groupId);
    }

    // The custom columns of the board ("paid booklet unit 3", "received the review notes").
    public interface ITrackingColumnService
    {
        Task<List<TrackingColumnDto>> ListAsync(bool includeArchived);
        Task<Result<TrackingColumnDto>> CreateAsync(SaveTrackingColumnRequest request);
        Task<Result<TrackingColumnDto>> UpdateAsync(int columnId, SaveTrackingColumnRequest request);
        Task<Result> SetArchivedAsync(int columnId, bool isArchived);
    }
}

namespace ELearning.Services.Abstraction
{
    // The staff alerts bell (teacher and assistants).
    public interface IStaffAlertService
    {
        Task<List<ELearning.Shared.DTOs.Alerts.StaffAlertDto>> ListOpenAsync();
        Task<ELearning.Shared.CommonResponses.Result> ResolveAsync(int alertId);
    }
}

namespace ELearning.Services.Abstraction
{
    // The teacher's own settings: how students pay (per month or per lesson).
    public interface ITeacherSettingsService
    {
        Task<ELearning.Shared.DTOs.Tracking.TeacherSettingsDto> GetAsync();
        Task<ELearning.Shared.CommonResponses.Result> SetPaymentModeAsync(ELearning.Shared.DTOs.Tracking.SetPaymentModeRequest request);
    }
}
