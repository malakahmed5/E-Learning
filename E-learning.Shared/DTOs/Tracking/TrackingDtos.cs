using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Tracking
{
    // Sent and received as text: "Present", "Late", "Absent".
    public enum AttendanceMark
    {
        Present = 1,
        Late = 2,
        Absent = 3,

        // Was absent, then made up the lesson with another group. Not counted as absent.
        MadeUp = 4,
    }

    public enum BoardFilter
    {
        // Did not pay the teacher's fee for the board's month.
        Unpaid,
        // Marked Absent at least once from Saturday of this week until today.
        AbsentThisWeek,
        // Has not done the custom column given in ColumnId.
        NotDone,
        // Did not hand in a homework of this month that is already closed (E13).
        MissedHomework,
    }

    // ---------- Reading the board ----------

    public class BoardQuery
    {
        [Range(1, int.MaxValue)]
        public int GroupId { get; set; }

        [Range(2020, 2100)]
        public int Year { get; set; }

        [Range(1, 12)]
        public int Month { get; set; }

        public BoardFilter? Filter { get; set; }

        // Needed when Filter is NotDone.
        public int? ColumnId { get; set; }

        // Part of the name or the phone number.
        [MaxLength(100)]
        public string? Search { get; set; }
    }

    public class BoardDto
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = default!;
        public int GradeLevel { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }

        // What this user may see and change (assistants: what the teacher allowed).
        // Hidden parts come back empty: no payment ticks, no columns.
        public bool CanMarkAttendance { get; set; }
        public bool CanSeePayments { get; set; }
        public bool CanUseColumns { get; set; }
        public bool CanSeeHomework { get; set; }

        // "PerMonth" or "PerLesson" (the teacher's choice; PerMonth until the teacher chooses).
        public string PaymentMode { get; set; } = "PerMonth";

        // Students of other groups who made up a lesson in this group this month.
        public List<BoardGuestDto> Guests { get; set; } = [];

        // Egypt's date today. The website uses it to tell past lessons from future ones.
        public DateOnly Today { get; set; }

        // Every lesson date of the group in this month, in order.
        public List<DateOnly> LessonDates { get; set; } = [];

        // The custom columns that apply to this group's grade (archived ones are left out).
        public List<BoardColumnDto> Columns { get; set; } = [];

        // Active students in the group, before the filter and search were applied.
        public int TotalStudents { get; set; }

        public List<BoardRowDto> Rows { get; set; } = [];
    }

    public class BoardColumnDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
    }

    public class BoardRowDto
    {
        public int StudentId { get; set; }
        public string FullName { get; set; } = default!;
        public string PhoneNumber { get; set; } = default!;

        // Only the dates that have a mark. A missing date is an empty cell.
        public List<AttendanceCellDto> Attendance { get; set; } = [];

        public bool IsPaid { get; set; }

        // Teachers paid per lesson: the lesson dates of this month that are paid.
        public List<DateOnly> PaidLessonDates { get; set; } = [];

        public List<int> DoneColumnIds { get; set; } = [];

        // The homework of each lesson of the month that has one (E13). Only for staff with the "Exams" permission.
        public List<BoardHomeworkCellDto> Homework { get; set; } = [];
    }

    public class BoardHomeworkCellDto
    {
        public DateOnly Date { get; set; }
        public ELearning.Shared.DTOs.Exams.StudentHomeworkState State { get; set; }
        // Only after approval (or zero when not handed in).
        public decimal? Score { get; set; }
        public int MaxScore { get; set; }
    }

    public class AttendanceCellDto
    {
        public DateOnly Date { get; set; }
        public AttendanceMark Status { get; set; }
    }

    // ---------- Changing the board ----------

    public class SetAttendanceRequest
    {
        [Range(1, int.MaxValue)]
        public int StudentId { get; set; }

        public DateOnly Date { get; set; }

        // Null clears the cell.
        public AttendanceMark? Status { get; set; }
    }

    public class CloseLessonRequest
    {
        [Range(1, int.MaxValue)]
        public int GroupId { get; set; }

        public DateOnly Date { get; set; }
    }

    public class CloseLessonResponse
    {
        // How many students were still empty and are now Absent.
        public int MarkedAbsent { get; set; }
    }

    public class SetPaymentRequest
    {
        [Range(1, int.MaxValue)]
        public int StudentId { get; set; }

        [Range(2020, 2100)]
        public int Year { get; set; }

        [Range(1, 12)]
        public int Month { get; set; }

        public bool IsPaid { get; set; }
    }

    public class SetMarkRequest
    {
        [Range(1, int.MaxValue)]
        public int StudentId { get; set; }

        [Range(1, int.MaxValue)]
        public int ColumnId { get; set; }

        public bool IsDone { get; set; }
    }

    // ---------- Custom columns ----------

    public class SaveTrackingColumnRequest
    {
        [Required, MinLength(2), MaxLength(100)]
        public string Name { get; set; } = default!;

        // Empty = all grades.
        [Range(1, 6)]
        public int? GradeLevel { get; set; }
    }

    public class SetArchivedRequest
    {
        public bool IsArchived { get; set; }
    }

    public class TrackingColumnDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public int? GradeLevel { get; set; }
        public bool IsArchived { get; set; }
        public DateTime CreatedAt { get; set; }

        // How many students have it ticked.
        public int DoneCount { get; set; }
    }

    // ---------- Payment per lesson ----------

    public class SetLessonPaymentRequest
    {
        [Range(1, int.MaxValue)]
        public int StudentId { get; set; }

        public DateOnly Date { get; set; }
        public bool IsPaid { get; set; }
    }

    // ---------- Make-up lessons ----------

    // A student of another group (same grade) attends this group's lesson to make up a missed one.
    public class MakeUpRequest
    {
        [Range(1, int.MaxValue)]
        public int StudentId { get; set; }

        // The group whose lesson the student attends.
        [Range(1, int.MaxValue)]
        public int HostGroupId { get; set; }

        // The date of that lesson.
        public DateOnly Date { get; set; }

        // The lesson of the student's own group that was missed.
        public DateOnly ForDate { get; set; }
    }

    public class BoardGuestDto
    {
        public int StudentId { get; set; }
        public string FullName { get; set; } = default!;
        public string GroupName { get; set; } = default!;
        public DateOnly Date { get; set; }
        public DateOnly ForDate { get; set; }
    }

    // Students who can make up a lesson in a group: same grade, another group.
    public class MakeUpCandidateDto
    {
        public int StudentId { get; set; }
        public string FullName { get; set; } = default!;
        public string PhoneNumber { get; set; } = default!;
        public string GroupName { get; set; } = default!;
    }

    // ---------- QR cards ----------

    public class ScanCardRequest
    {
        [Range(1, int.MaxValue)]
        public int GroupId { get; set; }

        [Required, MaxLength(40)]
        public string CardCode { get; set; } = default!;
    }

    public class ScanResultDto
    {
        public int StudentId { get; set; }
        public string FullName { get; set; } = default!;
        public AttendanceMark Status { get; set; }

        // True when the student already had a mark today (the scan changed nothing).
        public bool AlreadyMarked { get; set; }
    }

    public class StudentCardDto
    {
        public int StudentId { get; set; }
        public string FullName { get; set; } = default!;
        public string GroupName { get; set; } = default!;
        public int GradeLevel { get; set; }
        public string CardCode { get; set; } = default!;
    }

    // ---------- Teacher settings ----------

    public class TeacherSettingsDto
    {
        // "PerMonth", "PerLesson", or null when the teacher has not chosen yet.
        public string? PaymentMode { get; set; }
    }

    public class SetPaymentModeRequest
    {
        [Required, RegularExpression("^(PerMonth|PerLesson)$")]
        public string PaymentMode { get; set; } = default!;
    }
}
