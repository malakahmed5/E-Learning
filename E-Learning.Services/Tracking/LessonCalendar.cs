namespace ELearning.Services.Tracking
{
    // Date rules of the board. Pure functions, so they are unit tested without a database.
    public static class LessonCalendar
    {
        // Egypt's clock. Lessons, "today" and "this week" are all Egyptian dates:
        // at 1 a.m. in Cairo the UTC date is still yesterday.
        private static readonly TimeZoneInfo Egypt = FindEgyptTimeZone();

        public static DateOnly EgyptToday(TimeProvider clock)
        {
            return ToEgyptDate(clock.GetUtcNow());
        }

        public static DateOnly ToEgyptDate(DateTimeOffset moment)
        {
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Egypt).DateTime);
        }

        // Every date in the month that falls on one of the group's lesson days, in order.
        public static List<DateOnly> LessonDatesInMonth(int year, int month, IEnumerable<DayOfWeek> lessonDays)
        {
            var days = lessonDays.ToHashSet();
            var dates = new List<DateOnly>();

            var date = new DateOnly(year, month, 1);
            while (date.Month == month)
            {
                if (days.Contains(date.DayOfWeek))
                    dates.Add(date);
                date = date.AddDays(1);
            }
            return dates;
        }

        // An Egyptian clock time ("Saturday 18:00 in Cairo") as UTC, for storing and comparing moments.
        // Summer time (when Egypt uses it) is handled by the time zone rules.
        public static DateTime EgyptToUtc(DateTime egyptLocal)
        {
            var local = DateTime.SpecifyKind(egyptLocal, DateTimeKind.Unspecified);
            // The hour skipped when summer time starts does not exist on the clock: use the next real minute.
            if (Egypt.IsInvalidTime(local))
                local = local.AddHours(1);
            return TimeZoneInfo.ConvertTimeToUtc(local, Egypt);
        }

        // The Egyptian school week starts on Saturday.
        public static DateOnly WeekStart(DateOnly date)
        {
            var daysSinceSaturday = ((int)date.DayOfWeek - (int)DayOfWeek.Saturday + 7) % 7;
            return date.AddDays(-daysSinceSaturday);
        }

        public static DateOnly FirstOfMonth(int year, int month)
        {
            return new DateOnly(year, month, 1);
        }

        // Linux servers know "Africa/Cairo"; older Windows setups only know "Egypt Standard Time".
        private static TimeZoneInfo FindEgyptTimeZone()
        {
            foreach (var id in new[] { "Africa/Cairo", "Egypt Standard Time" })
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(id);
                }
                catch (TimeZoneNotFoundException)
                {
                    // Try the next name.
                }
            }
            throw new InvalidOperationException("Egypt's time zone is not installed on this server.");
        }
    }
}
