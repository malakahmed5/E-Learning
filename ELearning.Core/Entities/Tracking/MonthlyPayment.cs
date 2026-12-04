using ELearning.Core.Entities.Students;

namespace ELearning.Core.Entities.Tracking
{
    // The student paid the teacher's own fee for this month (cash at the center).
    // The row existing means "paid"; marking "not paid" removes it. The activity log keeps the history.
    public class MonthlyPayment : BaseEntity<int>
    {
        public int StudentId { get; set; }
        public Student Student { get; set; } = default!;

        // Always the first day of the month.
        public DateOnly Month { get; set; }
    }
}

namespace ELearning.Core.Entities.Tracking
{
    // Teachers paid per lesson: the student paid for this lesson. The row existing means "paid".
    public class LessonPayment : BaseEntity<int>
    {
        public int StudentId { get; set; }
        public Students.Student Student { get; set; } = default!;

        public DateOnly LessonDate { get; set; }
    }
}
