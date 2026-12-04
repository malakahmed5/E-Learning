using ELearning.Core.Entities.Groups;
using ELearning.Core.Entities.Students;

namespace ELearning.Core.Entities.Tracking
{
    public enum AttendanceStatus
    {
        Present = 1,
        Late = 2,
        Absent = 3,

        // Was absent, then attended another group's lesson as a make-up (decision D4.6). Not counted as absent.
        MadeUp = 4,
    }

    // One student on one lesson date. An empty cell on the board has no row.
    public class AttendanceRecord : BaseEntity<int>
    {
        public int StudentId { get; set; }
        public Student Student { get; set; } = default!;

        // The student's group on that day (kept even if the student moves to another group later).
        public int GroupId { get; set; }
        public Group Group { get; set; } = default!;

        public DateOnly LessonDate { get; set; }
        public AttendanceStatus Status { get; set; }

        // Set on a make-up visit: the student attended this lesson of another group (GroupId) to make up
        // for the missed lesson of their own group on this date.
        public DateOnly? MakeUpForDate { get; set; }
    }
}
