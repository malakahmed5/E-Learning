using ELearning.Core.Entities.Groups;

namespace ELearning.Core.Entities.Tracking
{
    // A column the teacher or an assistant adds to the board, for example "paid booklet unit 3".
    // It is not tied to a month: it stays on the board until it is archived.
    public class TrackingColumn : BaseEntity<int>
    {
        public string Name { get; set; } = default!;

        // Null = shown for every grade.
        public GradeLevel? GradeLevel { get; set; }

        public bool IsArchived { get; set; }

        public ICollection<TrackingMark> Marks { get; set; } = [];
    }

    // A ticked custom column for one student. The row existing means "done".
    public class TrackingMark : BaseEntity<int>
    {
        public int ColumnId { get; set; }
        public TrackingColumn Column { get; set; } = default!;

        public int StudentId { get; set; }
        public Students.Student Student { get; set; } = default!;
    }
}
