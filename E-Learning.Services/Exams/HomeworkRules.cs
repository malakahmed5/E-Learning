using ELearning.Core.Entities.Exams;
using ELearning.Shared.DTOs.Exams;

namespace ELearning.Services.Exams
{
    // Small rules of homework, kept apart so they are unit tested without a database.
    public static class HomeworkRules
    {
        // Multiple choice and true/false get their grade at once: all the marks or none.
        // Written and photo answers return null: a person grades them (E11).
        public static decimal? AutoGrade(Question question, int points, HomeworkAnswer? answer)
        {
            switch (question.Type)
            {
                case QuestionType.MultipleChoice:
                    var right = question.Choices.OrderBy(c => c.SortOrder).Select((c, index) => (c, Number: index + 1)).FirstOrDefault(x => x.c.IsCorrect).Number;
                    return answer?.ChoiceNumber is not null && answer.ChoiceNumber == right ? points : 0;
                case QuestionType.TrueFalse:
                    return answer?.TrueFalse is not null && answer.TrueFalse == question.CorrectAnswer ? points : 0;
                default:
                    // A written or photo question left empty is simply zero: there is nothing to grade.
                    return IsEmpty(answer) ? 0 : null;
            }
        }

        public static bool IsEmpty(HomeworkAnswer? answer)
        {
            return answer is null
                   || (answer.ChoiceNumber is null && answer.TrueFalse is null && string.IsNullOrWhiteSpace(answer.Text) && answer.PhotoId is null);
        }

        // What the homework looks like to one student right now.
        public static StudentHomeworkState StateOf(DateTime now, DateTime opensAt, DateTime closesAt, SubmissionStatus? submission)
        {
            if (submission == SubmissionStatus.Approved)
                return StudentHomeworkState.Approved;
            if (submission == SubmissionStatus.Submitted)
                return StudentHomeworkState.Submitted;
            if (now < opensAt)
                return StudentHomeworkState.Upcoming;
            if (now >= closesAt)
                return StudentHomeworkState.Missed;
            return StudentHomeworkState.Open;
        }

        // Picks the questions of one quiz try (E7): different on each try when the bank allows it.
        // Questions never used in an earlier try come first; only when there are not enough, used ones fill the rest.
        public static List<int> PickQuiz(IReadOnlyCollection<int> candidates, int count, IReadOnlySet<int> usedBefore, Random random)
        {
            var fresh = candidates.Where(id => !usedBefore.Contains(id)).OrderBy(_ => random.Next()).ToList();
            var used = candidates.Where(usedBefore.Contains).OrderBy(_ => random.Next()).ToList();
            return fresh.Concat(used).Take(count).ToList();
        }

        // Passed when the share of right answers reaches the teacher's pass mark.
        public static bool QuizPassed(int score, int maxScore, int passPercent)
        {
            return maxScore > 0 && score * 100 >= passPercent * maxScore;
        }

        // The total, once every answer has a grade; null while some answer still waits for a person.
        public static decimal? Total(IEnumerable<decimal?> awarded)
        {
            var list = awarded.ToList();
            return list.Any(a => a is null) ? null : list.Sum(a => a!.Value);
        }
    }
}
