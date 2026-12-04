using ELearning.Services.Tracking;

namespace ELearning.Services.Exams
{
    // When a lesson's homework opens and closes (decision E6, docs/12):
    // it opens when the lesson ends, and closes a set number of hours before the group's next lesson starts.
    // Times are Egyptian clock times turned into UTC. Pure functions, so they are unit tested without a database.
    public static class HomeworkSchedule
    {
        public sealed record Lesson(DayOfWeek Day, TimeOnly Start, TimeOnly End);

        public sealed record Window(DateTime OpensAtUtc, DateTime ClosesAtUtc, DateOnly NextLessonDate);

        // Null when the date is not one of the group's lesson days.
        public static Window? For(DateOnly lessonDate, IReadOnlyCollection<Lesson> lessons, int closeHoursBefore)
        {
            var today = lessons.Where(l => l.Day == lessonDate.DayOfWeek).OrderBy(l => l.Start).FirstOrDefault();
            if (today is null || lessons.Count == 0)
                return null;

            var opensLocal = lessonDate.ToDateTime(today.End);

            // The next lesson: the first one after this lesson date (a group may have one lesson a week,
            // then the next is the same weekday a week later).
            DateOnly nextDate = lessonDate;
            Lesson? next = null;
            for (var offset = 1; offset <= 7 && next is null; offset++)
            {
                nextDate = lessonDate.AddDays(offset);
                next = lessons.Where(l => l.Day == nextDate.DayOfWeek).OrderBy(l => l.Start).FirstOrDefault();
            }

            var nextStartLocal = nextDate.ToDateTime(next!.Start);
            var closesLocal = nextStartLocal.AddHours(-Math.Max(0, closeHoursBefore));

            // Lessons too close together for the chosen hours: keep it open until the next lesson starts.
            if (closesLocal <= opensLocal)
                closesLocal = nextStartLocal;

            return new Window(LessonCalendar.EgyptToUtc(opensLocal), LessonCalendar.EgyptToUtc(closesLocal), nextDate);
        }
    }
}
