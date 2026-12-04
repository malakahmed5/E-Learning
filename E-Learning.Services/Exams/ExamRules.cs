using ELearning.Core.Entities.Exams;
using ELearning.Shared.DTOs.Exams;

namespace ELearning.Services.Exams
{
    // Small rules of online exams (decisions E8, E10), kept apart so they are unit tested without a database.
    public static class ExamRules
    {
        // When one student's time runs out.
        // Fixed time: everyone ends together (a late start has less time). Window: the student's own duration, never past the end.
        public static DateTime DeadlineFor(ExamTiming timing, DateTime startsAt, DateTime endsAt, int durationMinutes, DateTime startedAt)
        {
            if (timing == ExamTiming.FixedTime)
                return startsAt.AddMinutes(durationMinutes) < endsAt ? startsAt.AddMinutes(durationMinutes) : endsAt;
            var own = startedAt.AddMinutes(durationMinutes);
            return own < endsAt ? own : endsAt;
        }

        public static ExamPhase PhaseOf(DateTime now, DateTime startsAt, DateTime endsAt)
        {
            if (now < startsAt)
                return ExamPhase.Upcoming;
            return now < endsAt ? ExamPhase.Running : ExamPhase.Ended;
        }

        // A random order of 1..count (E10). Returned as the original positions in the new order.
        public static List<int> Shuffle(int count, Random random)
        {
            return Enumerable.Range(1, count).OrderBy(_ => random.Next()).ToList();
        }

        // The student's exam, from the attempts' statuses (newest last).
        public static StudentHomeworkState StateOf(DateTime now, DateTime startsAt, DateTime endsAt, int maxAttempts, IReadOnlyList<(SubmissionStatus Status, DateTime Deadline)> attempts)
        {
            if (attempts.Any(a => a.Status == SubmissionStatus.InProgress && a.Deadline > now))
                return StudentHomeworkState.Open;
            if (attempts.Any(a => a.Status == SubmissionStatus.Approved))
                return StudentHomeworkState.Approved;
            var finished = attempts.Any(a => a.Status != SubmissionStatus.InProgress || a.Deadline <= now);
            var phase = PhaseOf(now, startsAt, endsAt);
            if (phase == ExamPhase.Upcoming)
                return StudentHomeworkState.Upcoming;
            if (phase == ExamPhase.Running && attempts.Count < maxAttempts)
                return StudentHomeworkState.Open;
            return finished ? StudentHomeworkState.Submitted : StudentHomeworkState.Missed;
        }
    }
}
