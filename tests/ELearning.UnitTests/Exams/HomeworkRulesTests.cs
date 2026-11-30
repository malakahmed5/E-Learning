using ELearning.Core.Entities.Exams;
using ELearning.Services.Exams;
using ELearning.Shared.DTOs.Exams;

namespace ELearning.UnitTests.Exams
{
    // Automatic grading and the homework state as the student sees it (Module 5, phase 2).
    public class HomeworkRulesTests
    {
        private static Question MultipleChoice(int rightNumber) => new()
        {
            Type = QuestionType.MultipleChoice,
            Choices = Enumerable.Range(1, 4).Select(n => new QuestionChoice { SortOrder = n, Text = $"c{n}", IsCorrect = n == rightNumber }).ToList(),
        };

        [Fact]
        public void The_right_choice_gets_all_the_marks_and_a_wrong_or_empty_one_gets_zero()
        {
            var question = MultipleChoice(rightNumber: 3);

            Assert.Equal(2, HomeworkRules.AutoGrade(question, 2, new HomeworkAnswer { ChoiceNumber = 3 }));
            Assert.Equal(0, HomeworkRules.AutoGrade(question, 2, new HomeworkAnswer { ChoiceNumber = 1 }));
            Assert.Equal(0, HomeworkRules.AutoGrade(question, 2, null));
        }

        [Fact]
        public void The_right_choice_is_found_by_its_order_not_by_the_order_in_the_list()
        {
            var question = MultipleChoice(rightNumber: 2);
            question.Choices = question.Choices.Reverse().ToList(); // loaded in another order

            Assert.Equal(1, HomeworkRules.AutoGrade(question, 1, new HomeworkAnswer { ChoiceNumber = 2 }));
        }

        [Fact]
        public void True_false_is_graded_against_the_saved_answer()
        {
            var question = new Question { Type = QuestionType.TrueFalse, CorrectAnswer = false };

            Assert.Equal(1, HomeworkRules.AutoGrade(question, 1, new HomeworkAnswer { TrueFalse = false }));
            Assert.Equal(0, HomeworkRules.AutoGrade(question, 1, new HomeworkAnswer { TrueFalse = true }));
        }

        [Fact]
        public void Written_and_photo_answers_wait_for_a_person_unless_they_are_empty()
        {
            var written = new Question { Type = QuestionType.Written };
            var photo = new Question { Type = QuestionType.Photo };

            Assert.Null(HomeworkRules.AutoGrade(written, 5, new HomeworkAnswer { Text = "I = V / R" }));
            Assert.Null(HomeworkRules.AutoGrade(photo, 5, new HomeworkAnswer { PhotoId = 7 }));
            Assert.Equal(0, HomeworkRules.AutoGrade(written, 5, new HomeworkAnswer { Text = "   " }));
            Assert.Equal(0, HomeworkRules.AutoGrade(photo, 5, null));
        }

        [Fact]
        public void The_total_waits_until_every_answer_is_graded()
        {
            Assert.Null(HomeworkRules.Total([2m, null, 1m]));
            Assert.Equal(3.5m, HomeworkRules.Total([2m, 1.5m]));
        }

        [Theory]
        [InlineData(-1, null, StudentHomeworkState.Upcoming)]
        [InlineData(1, null, StudentHomeworkState.Open)]
        [InlineData(1, SubmissionStatus.InProgress, StudentHomeworkState.Open)]
        [InlineData(5, SubmissionStatus.InProgress, StudentHomeworkState.Missed)]   // closed without handing in
        [InlineData(5, null, StudentHomeworkState.Missed)]
        [InlineData(5, SubmissionStatus.Submitted, StudentHomeworkState.Submitted)]
        [InlineData(1, SubmissionStatus.Approved, StudentHomeworkState.Approved)]
        public void The_state_depends_on_the_time_and_the_hand_in(int hoursAfterOpening, SubmissionStatus? submission, StudentHomeworkState expected)
        {
            var opens = new DateTime(2026, 11, 28, 16, 0, 0);
            var closes = opens.AddHours(3);

            Assert.Equal(expected, HomeworkRules.StateOf(opens.AddHours(hoursAfterOpening), opens, closes, submission));
        }
    }
}
