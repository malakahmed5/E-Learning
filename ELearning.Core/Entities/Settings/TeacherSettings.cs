namespace ELearning.Core.Entities.Settings
{
    // How the teacher's students pay the teacher (decision D4.1). Chosen once, when the teacher first logs in.
    public enum PaymentMode
    {
        // One tick for the whole month; it shows on every lesson of that month.
        PerMonth = 1,

        // A payment tick next to every attendance cell.
        PerLesson = 2,
    }

    // The teacher's own settings. One row only (Id = 1) in each teacher database.
    public class TeacherSettings : BaseEntity<int>
    {
        public const int SingleRowId = 1;

        // Null until the teacher chooses (the website asks at the first login).
        public PaymentMode? PaymentMode { get; set; }

        // Module 6 (docs/13: A13): how many chatbot messages each student may send per day.
        public int ChatDailyLimit { get; set; } = DefaultChatDailyLimit;

        public const int DefaultChatDailyLimit = 20;

        // Module 7 (docs/14: P2, P3): point values, set by each teacher.
        public int AttendancePoints { get; set; } = DefaultAttendancePoints;
        public int HomeworkOnTimePoints { get; set; } = DefaultHomeworkOnTimePoints;
        // Up to this many points by the homework's mark (80% = 0.8 × this).
        public int HomeworkMarkPoints { get; set; } = DefaultHomeworkMarkPoints;
        // Up to this many points by the exam's mark.
        public int ExamMarkPoints { get; set; } = DefaultExamMarkPoints;

        // Module 7 (P9): when a student "needs follow-up".
        public int FollowUpAbsencesInARow { get; set; } = DefaultFollowUpAbsencesInARow;
        public int FollowUpMissedHomeworks { get; set; } = DefaultFollowUpMissedHomeworks;
        public int FollowUpGradePercent { get; set; } = DefaultFollowUpGradePercent;

        // Module 8 (docs/15: W2, W7, W8): WhatsApp messages to parents.
        // The teacher's own WhatsApp number; null until connected.
        public string? WhatsAppNumber { get; set; }
        public bool SendAbsence { get; set; } = true;
        public bool SendMissedHomework { get; set; } = true;
        public bool SendExamGrade { get; set; } = true;
        public bool SendMonthlyReport { get; set; } = true;
        // The day the teacher's month ends (1–28); 0 = the last day of the month.
        public int ReportDay { get; set; }

        public const int DefaultAttendancePoints = 1;
        public const int DefaultHomeworkOnTimePoints = 2;
        public const int DefaultHomeworkMarkPoints = 3;
        public const int DefaultExamMarkPoints = 10;
        public const int DefaultFollowUpAbsencesInARow = 2;
        public const int DefaultFollowUpMissedHomeworks = 2;
        public const int DefaultFollowUpGradePercent = 50;
    }
}
