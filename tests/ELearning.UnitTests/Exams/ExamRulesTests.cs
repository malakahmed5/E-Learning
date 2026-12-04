using ELearning.Core.Entities.Exams;
using ELearning.Services.Exams;
using ELearning.Shared.DTOs.Exams;

namespace ELearning.UnitTests.Exams
{
    // The exam clock, phases, shuffling and the student's state (Module 5, phase 3: E8, E10).
    public class ExamRulesTests
    {
        private static readonly DateTime Start = new(2026, 12, 5, 16, 0, 0);

        [Fact]
        public void In_a_fixed_time_exam_everyone_ends_together_and_a_late_start_has_less_time()
        {
            var end = Start.AddMinutes(60);
            Assert.Equal(end, ExamRules.DeadlineFor(ExamTiming.FixedTime, Start, end, 60, Start));
            Assert.Equal(end, ExamRules.DeadlineFor(ExamTiming.FixedTime, Start, end, 60, Start.AddMinutes(20)));
        }

        [Fact]
        public void In_a_window_each_student_gets_the_full_duration_but_never_past_the_end()
        {
            var end = Start.AddHours(48);
            Assert.Equal(Start.AddHours(10).AddMinutes(45), ExamRules.DeadlineFor(ExamTiming.Window, Start, end, 45, Start.AddHours(10)));
            // Starting 20 minutes before the window closes leaves 20 minutes, not 45.
            Assert.Equal(end, ExamRules.DeadlineFor(ExamTiming.Window, Start, end, 45, end.AddMinutes(-20)));
        }

        [Fact]
        public void The_phase_follows_the_clock()
        {
            var end = Start.AddHours(1);
            Assert.Equal(ExamPhase.Upcoming, ExamRules.PhaseOf(Start.AddMinutes(-1), Start, end));
            Assert.Equal(ExamPhase.Running, ExamRules.PhaseOf(Start, Start, end));
            Assert.Equal(ExamPhase.Ended, ExamRules.PhaseOf(end, Start, end));
        }

        [Fact]
        public void Shuffling_keeps_every_position_exactly_once()
        {
            var order = ExamRules.Shuffle(10, new Random(4));
            Assert.Equal(Enumerable.Range(1, 10), order.Order());
        }

        [Fact]
        public void Two_students_usually_get_different_orders()
        {
            var first = ExamRules.Shuffle(8, new Random(1));
            var second = ExamRules.Shuffle(8, new Random(2));
            Assert.NotEqual(first, second);
        }

        [Fact]
        public void The_students_state_from_the_clock_and_the_attempts()
        {
            var end = Start.AddHours(2);
            var running = Start.AddMinutes(30);
            List<(SubmissionStatus, DateTime)> none = [];

            Assert.Equal(StudentHomeworkState.Upcoming, ExamRules.StateOf(Start.AddMinutes(-5), Start, end, 1, none));
            Assert.Equal(StudentHomeworkState.Open, ExamRules.StateOf(running, Start, end, 1, none));
            Assert.Equal(StudentHomeworkState.Missed, ExamRules.StateOf(end.AddMinutes(1), Start, end, 1, none));

            // An attempt in progress, then handed in, then approved.
            Assert.Equal(StudentHomeworkState.Open, ExamRules.StateOf(running, Start, end, 1, [(SubmissionStatus.InProgress, running.AddMinutes(30))]));
            Assert.Equal(StudentHomeworkState.Submitted, ExamRules.StateOf(running, Start, end, 1, [(SubmissionStatus.Submitted, running)]));
            Assert.Equal(StudentHomeworkState.Approved, ExamRules.StateOf(end.AddDays(1), Start, end, 1, [(SubmissionStatus.Approved, running)]));

            // The time of an attempt ran out before anyone looked: it counts as handed in.
            Assert.Equal(StudentHomeworkState.Submitted, ExamRules.StateOf(end.AddMinutes(1), Start, end, 1, [(SubmissionStatus.InProgress, running)]));

            // One attempt used of two, while the exam runs: another one is possible.
            Assert.Equal(StudentHomeworkState.Open, ExamRules.StateOf(running, Start, end, 2, [(SubmissionStatus.Submitted, running)]));
        }
    }
}
