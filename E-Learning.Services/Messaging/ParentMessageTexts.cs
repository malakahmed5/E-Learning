using System.Globalization;

namespace ELearning.Services.Messaging
{
    // Module 8 (docs/15: W6, W8): the texts parents receive, and the report period. Pure functions for the unit tests.
    public static class ParentMessageTexts
    {
        private static readonly CultureInfo Arabic = new("ar-EG");

        public static string Day(DateOnly date) => date.ToString("dddd d MMMM", Arabic);

        public static string Absence(string teacher, string student, DateOnly date)
            => $"ولي أمر الطالب {student}: ابنكم غاب عن حصة {Day(date)} مع {teacher}.";

        public static string MissedHomework(string teacher, string student, string homework)
            => $"ولي أمر الطالب {student}: ميعاد تسليم واجب «{homework}» عدّى ومتسلّمش. ({teacher})";

        public static string ExamGrade(string teacher, string student, string exam, decimal score, int max)
            => $"ولي أمر الطالب {student}: درجته في «{exam}» هي {Number(score)} من {max}. ({teacher})";

        public sealed record ReportFacts(int Lessons, int Attended, int Absent, int HomeworkDue, int HomeworkHandedIn, decimal? HomeworkAverage, decimal? ExamAverage, decimal Points, int Rank, int Of);

        public static string MonthlyReport(string teacher, string student, DateOnly from, DateOnly to, ReportFacts facts)
        {
            var lines = new List<string>
            {
                $"تقرير الطالب {student} مع {teacher} من {from.ToString("d MMMM", Arabic)} لـ {to.ToString("d MMMM", Arabic)}:",
                $"• الحضور: {facts.Attended} من {facts.Lessons} حصة (غياب {facts.Absent})",
                $"• الواجبات: سلّم {facts.HomeworkHandedIn} من {facts.HomeworkDue}" + (facts.HomeworkAverage is null ? "" : $"، المتوسط {Number(facts.HomeworkAverage.Value)}%"),
            };
            if (facts.ExamAverage is not null)
                lines.Add($"• الامتحانات: المتوسط {Number(facts.ExamAverage.Value)}%");
            lines.Add($"• النقاط: {Number(facts.Points)}، الترتيب {facts.Rank} من {facts.Of}");
            return string.Join("\n", lines);
        }

        private static string Number(decimal value) => value == Math.Floor(value) ? ((int)value).ToString(CultureInfo.InvariantCulture) : value.ToString("0.#", CultureInfo.InvariantCulture);

        // W8: the teacher's month ends on "endDay" (1–28), or on the last day of the month when 0.
        // Returns the period that ends today, or null when today is not the end of the teacher's month.
        public static (DateOnly From, DateOnly To)? ReportPeriodEndingOn(DateOnly today, int endDay)
        {
            var lastDay = DateTime.DaysInMonth(today.Year, today.Month);
            var thisEnd = endDay <= 0 || endDay > lastDay ? lastDay : endDay;
            if (today.Day != thisEnd)
                return null;
            var previous = today.AddMonths(-1);
            var previousLast = DateTime.DaysInMonth(previous.Year, previous.Month);
            var previousEnd = endDay <= 0 || endDay > previousLast ? previousLast : endDay;
            var from = new DateOnly(previous.Year, previous.Month, previousEnd).AddDays(1);
            return (from, today);
        }
    }
}
