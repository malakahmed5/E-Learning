using ELearning.Services.Tracking;

namespace ELearning.UnitTests.Tracking
{
    public class LessonCalendarTests
    {
        [Fact]
        public void A_saturday_and_tuesday_group_has_its_dates_listed_in_order()
        {
            // November 2026 starts on a Sunday.
            var dates = LessonCalendar.LessonDatesInMonth(2026, 11, [DayOfWeek.Tuesday, DayOfWeek.Saturday]);

            Assert.Equal(
                new[] { 3, 7, 10, 14, 17, 21, 24, 28 },
                dates.Select(d => d.Day));
            Assert.All(dates, d => Assert.Equal(11, d.Month));
        }

        [Fact]
        public void A_month_can_have_five_lessons_on_the_same_weekday()
        {
            // August 2026 starts on a Saturday.
            var dates = LessonCalendar.LessonDatesInMonth(2026, 8, [DayOfWeek.Saturday]);

            Assert.Equal(new[] { 1, 8, 15, 22, 29 }, dates.Select(d => d.Day));
        }

        [Fact]
        public void Two_lessons_on_the_same_day_give_one_date()
        {
            var dates = LessonCalendar.LessonDatesInMonth(2026, 11, [DayOfWeek.Saturday, DayOfWeek.Saturday]);

            Assert.Equal(4, dates.Count);
        }

        [Fact]
        public void February_of_a_leap_year_ends_on_the_29th()
        {
            var dates = LessonCalendar.LessonDatesInMonth(2028, 2, Enum.GetValues<DayOfWeek>());

            Assert.Equal(29, dates.Count);
            Assert.Equal(new DateOnly(2028, 2, 29), dates[^1]);
        }

        [Theory]
        [InlineData(2026, 11, 21, 2026, 11, 21)] // Saturday is the first day of its own week
        [InlineData(2026, 11, 26, 2026, 11, 21)] // Thursday
        [InlineData(2026, 11, 27, 2026, 11, 21)] // Friday is the last day of the week
        [InlineData(2026, 12, 1, 2026, 11, 28)]  // a week that crosses into the next month
        public void The_week_starts_on_saturday(int year, int month, int day, int startYear, int startMonth, int startDay)
        {
            var start = LessonCalendar.WeekStart(new DateOnly(year, month, day));

            Assert.Equal(new DateOnly(startYear, startMonth, startDay), start);
            Assert.Equal(DayOfWeek.Saturday, start.DayOfWeek);
        }

        [Fact]
        public void After_midnight_in_cairo_it_is_already_the_next_day_in_winter()
        {
            // 22:30 UTC on 26 November is 00:30 on 27 November in Cairo (UTC+2).
            var clock = new TestClock(new DateTimeOffset(2026, 11, 26, 22, 30, 0, TimeSpan.Zero));

            Assert.Equal(new DateOnly(2026, 11, 27), LessonCalendar.EgyptToday(clock));
        }

        [Fact]
        public void After_midnight_in_cairo_it_is_already_the_next_day_in_summer()
        {
            // Egypt uses summer time again since 2023: 21:30 UTC on 1 July is 00:30 on 2 July (UTC+3).
            var clock = new TestClock(new DateTimeOffset(2027, 7, 1, 21, 30, 0, TimeSpan.Zero));

            Assert.Equal(new DateOnly(2027, 7, 2), LessonCalendar.EgyptToday(clock));
        }

        [Fact]
        public void Before_midnight_in_cairo_it_is_still_the_same_day()
        {
            var clock = new TestClock(new DateTimeOffset(2026, 11, 26, 21, 30, 0, TimeSpan.Zero));

            Assert.Equal(new DateOnly(2026, 11, 26), LessonCalendar.EgyptToday(clock));
        }
    }
}
