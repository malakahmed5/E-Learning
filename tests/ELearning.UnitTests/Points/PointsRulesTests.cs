using ELearning.Core.Entities.Tracking;
using ELearning.Services.Points;

namespace ELearning.UnitTests.Points
{
    // Module 7 (docs/14: P3, P5, P9): how points add up, how places are shared, and when a student needs follow-up.
    public class PointsRulesTests
    {
        private static readonly PointValues Defaults = new(Attendance: 1, HomeworkOnTime: 2, HomeworkMark: 3, ExamMark: 10);

        [Fact]
        public void Points_come_from_attendance_on_time_homework_and_marks_by_percentage()
        {
            // 4 lessons = 4; homework on time with 8/10 = 2 + 2.4; late homework with 10/10 = 3; exam 16/20 = 8.
            var total = PointsRules.Total(Defaults, attended: 4,
                [new PointsRules.HomeworkResult(true, 8, 10), new PointsRules.HomeworkResult(false, 10, 10)],
                [new PointsRules.ExamResult(16, 20)]);
            Assert.Equal(19.4m, total);
        }

        [Fact]
        public void A_teacher_can_change_every_value()
        {
            var values = new PointValues(Attendance: 5, HomeworkOnTime: 0, HomeworkMark: 10, ExamMark: 100);
            Assert.Equal(5 * 2 + 5 + 50, PointsRules.Total(values, 2, [new PointsRules.HomeworkResult(true, 1, 2)], [new PointsRules.ExamResult(1, 2)]));
        }

        [Theory]
        [InlineData(5, 0, 0)]
        [InlineData(15, 10, 1)]
        [InlineData(-2, 10, 0)]
        public void A_percentage_is_never_below_zero_or_above_one(decimal score, int max, decimal expected)
        {
            Assert.Equal(expected, PointsRules.Percent(score, max));
        }

        [Fact]
        public void Equal_points_share_a_place()
        {
            var ranked = PointsRules.Rank([("سارة", 30m), ("أحمد", 30m), ("علي", 25m), ("منى", 40m)], s => s.Item2, s => s.Item1);
            Assert.Equal([1, 2, 2, 4], ranked.Select(r => r.Rank));
            Assert.Equal("منى", ranked[0].Item.Item1);
        }

        [Fact]
        public void Absences_in_a_row_are_counted_back_from_the_latest_lesson()
        {
            var day = new DateOnly(2026, 12, 1);
            Assert.Equal(2, PointsRules.AbsencesInARow([(day, AttendanceStatus.Present), (day.AddDays(3), AttendanceStatus.Absent), (day.AddDays(7), AttendanceStatus.Absent)]));
            Assert.Equal(0, PointsRules.AbsencesInARow([(day, AttendanceStatus.Absent), (day.AddDays(3), AttendanceStatus.MadeUp)]));
            Assert.Equal(0, PointsRules.AbsencesInARow([]));
        }

        [Fact]
        public void Grades_drop_when_the_last_two_exams_are_low_or_clearly_lower_than_before()
        {
            Assert.True(PointsRules.GradesDropped([0.9m, 0.4m, 0.5m], 50));
            Assert.False(PointsRules.GradesDropped([0.9m, 0.6m, 0.5m], 50));
            Assert.True(PointsRules.GradesDropped([0.95m, 0.9m, 0.7m, 0.65m], 50));
            Assert.False(PointsRules.GradesDropped([0.4m], 50));
        }
    }
}
