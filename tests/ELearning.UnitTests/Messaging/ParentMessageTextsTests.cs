using ELearning.Services.Messaging;

namespace ELearning.UnitTests.Messaging
{
    // Module 8 (docs/15: W6, W8): message texts and the teacher's report period.
    public class ParentMessageTextsTests
    {
        [Fact]
        public void With_month_end_on_the_25th_the_report_covers_the_26th_to_the_25th()
        {
            Assert.Equal((new DateOnly(2026, 11, 26), new DateOnly(2026, 12, 25)), ParentMessageTexts.ReportPeriodEndingOn(new DateOnly(2026, 12, 25), 25));
            Assert.Null(ParentMessageTexts.ReportPeriodEndingOn(new DateOnly(2026, 12, 24), 25));
        }

        [Fact]
        public void Month_end_zero_means_the_last_day_of_each_month()
        {
            Assert.Equal((new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28)), ParentMessageTexts.ReportPeriodEndingOn(new DateOnly(2027, 2, 28), 0));
            Assert.Equal((new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31)), ParentMessageTexts.ReportPeriodEndingOn(new DateOnly(2027, 3, 31), 0));
            Assert.Null(ParentMessageTexts.ReportPeriodEndingOn(new DateOnly(2027, 3, 30), 0));
        }

        [Fact]
        public void Texts_name_the_student_the_teacher_and_the_facts()
        {
            Assert.Contains("Ahmed", ParentMessageTexts.Absence("Mr X", "Ahmed", new DateOnly(2026, 12, 1)));
            Assert.Contains("درجته في «امتحان» هي 7.5 من 10", ParentMessageTexts.ExamGrade("Mr X", "Ahmed", "امتحان", 7.5m, 10));
            var report = ParentMessageTexts.MonthlyReport("Mr X", "Ahmed", new DateOnly(2026, 11, 26), new DateOnly(2026, 12, 25),
                new ParentMessageTexts.ReportFacts(8, 7, 1, 4, 3, 80, null, 42.5m, 3, 40));
            Assert.Contains("الحضور: 7 من 8 حصة (غياب 1)", report);
            Assert.Contains("سلّم 3 من 4، المتوسط 80%", report);
            Assert.DoesNotContain("الامتحانات", report);
            Assert.Contains("النقاط: 42.5، الترتيب 3 من 40", report);
        }
    }
}
