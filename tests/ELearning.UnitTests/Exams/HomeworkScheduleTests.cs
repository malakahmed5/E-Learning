using ELearning.Services.Exams;
using static ELearning.Services.Exams.HomeworkSchedule;

namespace ELearning.UnitTests.Exams
{
    // When homework opens and closes (decision E6). Egypt is UTC+2 in winter (no summer time on these dates).
    public class HomeworkScheduleTests
    {
        private static readonly Lesson Saturday = new(DayOfWeek.Saturday, new TimeOnly(16, 0), new TimeOnly(18, 0));
        private static readonly Lesson Tuesday = new(DayOfWeek.Tuesday, new TimeOnly(16, 0), new TimeOnly(18, 0));

        [Fact]
        public void Homework_opens_when_the_lesson_ends_and_closes_hours_before_the_next_lesson()
        {
            // Saturday 28 Nov 2026 lesson; the next is Tuesday 1 Dec at 16:00; close 2 hours before.
            var window = For(new DateOnly(2026, 11, 28), [Saturday, Tuesday], closeHoursBefore: 2)!;

            Assert.Equal(new DateTime(2026, 11, 28, 16, 0, 0), window.OpensAtUtc);   // 18:00 Cairo
            Assert.Equal(new DateTime(2026, 12, 1, 12, 0, 0), window.ClosesAtUtc);   // 14:00 Cairo
            Assert.Equal(new DateOnly(2026, 12, 1), window.NextLessonDate);
        }

        [Fact]
        public void A_group_with_one_lesson_a_week_gets_a_week_for_its_homework()
        {
            var window = For(new DateOnly(2026, 11, 28), [Saturday], closeHoursBefore: 0)!;

            Assert.Equal(new DateOnly(2026, 12, 5), window.NextLessonDate);
            Assert.Equal(new DateTime(2026, 12, 5, 14, 0, 0), window.ClosesAtUtc); // 16:00 Cairo
        }

        [Fact]
        public void Too_many_hours_never_close_the_homework_before_it_opens()
        {
            // Lessons on two days in a row: closing 48 hours before would be before the homework opens.
            var sunday = new Lesson(DayOfWeek.Sunday, new TimeOnly(16, 0), new TimeOnly(18, 0));
            var window = For(new DateOnly(2026, 11, 28), [Saturday, sunday], closeHoursBefore: 48)!;

            Assert.True(window.ClosesAtUtc > window.OpensAtUtc);
            Assert.Equal(new DateTime(2026, 11, 29, 14, 0, 0), window.ClosesAtUtc); // the next lesson's start
        }

        [Fact]
        public void A_date_that_is_not_a_lesson_day_has_no_homework_window()
        {
            Assert.Null(For(new DateOnly(2026, 11, 29), [Saturday, Tuesday], closeHoursBefore: 2)); // a Sunday
            Assert.Null(For(new DateOnly(2026, 11, 28), [], closeHoursBefore: 2));
        }
    }
}
