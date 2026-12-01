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
    }
}
