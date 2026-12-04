using ELearning.Core.Entities.Settings;
using ELearning.Core.Entities.Tracking;

namespace ELearning.Services.Points
{
    // Module 7 (docs/14: P1–P3, P6, P9): points and "needs follow-up", worked out from what is already kept
    // (attendance, approved homework and exams). Nothing is stored, so a changed value applies to the past too.
    // Pure functions, so the unit tests check them without a database.
    public static class PointsRules
    {
        public sealed record HomeworkResult(bool OnTime, decimal Score, int MaxScore);
        public sealed record ExamResult(decimal Score, int MaxScore);

        public static bool CountsAsAttended(AttendanceStatus status)
        {
            return status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.MadeUp;
        }

        // P3: attendance × value; homework = on-time points + mark points × percentage; exam = mark points × percentage.
        public static decimal Total(PointValues values, int attended, IEnumerable<HomeworkResult> homework, IEnumerable<ExamResult> exams)
        {
            decimal total = attended * values.Attendance;
            foreach (var item in homework)
            {
                if (item.OnTime)
                    total += values.HomeworkOnTime;
                total += values.HomeworkMark * Percent(item.Score, item.MaxScore);
            }
            foreach (var exam in exams)
                total += values.ExamMark * Percent(exam.Score, exam.MaxScore);
            return Math.Round(total, 1, MidpointRounding.AwayFromZero);
        }

        public static decimal Percent(decimal score, int max)
        {
            return max <= 0 ? 0 : Math.Clamp(score / max, 0, 1);
        }

        // P5, P7: equal points share a place ("1, 2, 2, 4").
        public static List<(T Item, int Rank)> Rank<T>(IEnumerable<T> items, Func<T, decimal> points, Func<T, string> name)
        {
            var ordered = items.OrderByDescending(points).ThenBy(name, StringComparer.Ordinal).ToList();
            var ranked = new List<(T, int)>(ordered.Count);
            for (var index = 0; index < ordered.Count; index++)
            {
                var rank = index > 0 && points(ordered[index]) == points(ordered[index - 1]) ? ranked[index - 1].Item2 : index + 1;
                ranked.Add((ordered[index], rank));
            }
            return ranked;
        }

        // ---------- P9: needs follow-up ----------

        // How many lessons in a row the student missed, counting back from the latest recorded lesson.
        public static int AbsencesInARow(IEnumerable<(DateOnly Date, AttendanceStatus Status)> records)
        {
            var count = 0;
            foreach (var record in records.OrderByDescending(r => r.Date))
            {
                if (record.Status != AttendanceStatus.Absent)
                    break;
                count++;
            }
            return count;
        }

        // The average of the last two approved exams (oldest first in the list) is under the line,
        // or clearly lower (20 points of percentage or more) than the two before.
        public static bool GradesDropped(IReadOnlyList<decimal> percentsOldestFirst, int linePercent)
        {
            if (percentsOldestFirst.Count < 2)
                return false;
            var last = (percentsOldestFirst[^1] + percentsOldestFirst[^2]) / 2 * 100;
            if (last < linePercent)
                return true;
            if (percentsOldestFirst.Count < 4)
                return false;
            var before = (percentsOldestFirst[^3] + percentsOldestFirst[^4]) / 2 * 100;
            return before - last >= 20;
        }
    }

    public sealed record PointValues(int Attendance, int HomeworkOnTime, int HomeworkMark, int ExamMark)
    {
        public static PointValues Of(TeacherSettings? settings) => settings is null
            ? new(TeacherSettings.DefaultAttendancePoints, TeacherSettings.DefaultHomeworkOnTimePoints, TeacherSettings.DefaultHomeworkMarkPoints, TeacherSettings.DefaultExamMarkPoints)
            : new(settings.AttendancePoints, settings.HomeworkOnTimePoints, settings.HomeworkMarkPoints, settings.ExamMarkPoints);
    }
}
