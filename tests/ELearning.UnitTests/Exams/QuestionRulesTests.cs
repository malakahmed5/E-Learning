using ELearning.Core.Entities.Exams;
using ELearning.Services.Exams;
using ELearning.Shared.DTOs.Exams;

namespace ELearning.UnitTests.Exams
{
    // White-box tests of the question bank rules (Module 5, phase 1), without a database.
    public class QuestionRulesTests
    {
        private static SaveQuestionRequest WithChoices(params (string Text, bool IsCorrect)[] choices) => new()
        {
            ChapterId = 1,
            Type = QuestionKind.MultipleChoice,
            Difficulty = Difficulty.Easy,
            Text = "سؤال",
            Choices = choices.Select(c => new QuestionChoiceDto { Text = c.Text, IsCorrect = c.IsCorrect }).ToList(),
        };

        [Fact]
        public void Two_to_six_choices_with_one_right_answer_are_accepted()
        {
            Assert.Null(QuestionBankService.CheckAnswers(QuestionType.MultipleChoice, WithChoices(("أ", true), ("ب", false))));
            Assert.Null(QuestionBankService.CheckAnswers(QuestionType.MultipleChoice,
                WithChoices(("1", false), ("2", false), ("3", false), ("4", false), ("5", false), ("6", true))));
        }

        [Fact]
        public void One_choice_or_seven_choices_are_refused()
        {
            Assert.Equal("Exams.ChoicesNeeded", QuestionBankService.CheckAnswers(QuestionType.MultipleChoice, WithChoices(("أ", true)))!.Code);
            Assert.Equal("Exams.ChoicesNeeded", QuestionBankService.CheckAnswers(QuestionType.MultipleChoice,
                WithChoices(("1", true), ("2", false), ("3", false), ("4", false), ("5", false), ("6", false), ("7", false)))!.Code);
        }

        [Fact]
        public void Choices_that_differ_only_in_capitals_or_spaces_count_as_the_same()
        {
            var error = QuestionBankService.CheckAnswers(QuestionType.MultipleChoice, WithChoices(("Ohm", true), (" ohm ", false)));
            Assert.Equal("Exams.ChoicesRepeated", error!.Code);
        }

        [Fact]
        public void Written_and_photo_questions_need_no_choices_and_true_false_needs_its_answer()
        {
            var noChoices = WithChoices();
            Assert.Null(QuestionBankService.CheckAnswers(QuestionType.Written, noChoices));
            Assert.Null(QuestionBankService.CheckAnswers(QuestionType.Photo, noChoices));
            Assert.Equal("Exams.TrueFalseAnswerNeeded", QuestionBankService.CheckAnswers(QuestionType.TrueFalse, noChoices)!.Code);

            noChoices.CorrectAnswer = false;
            Assert.Null(QuestionBankService.CheckAnswers(QuestionType.TrueFalse, noChoices));
        }

        // ---------- Moving chapters and topics ----------

        private sealed class Item(string name)
        {
            public string Name { get; } = name;
            public int Order { get; set; }
        }

        private static List<Item> Items(params string[] names) => names.Select(n => new Item(n)).ToList();

        [Fact]
        public void Moving_up_swaps_with_the_one_before_and_numbers_from_one()
        {
            var items = Items("a", "b", "c");

            CurriculumService.Swap(items, items[2], -1, (item, order) => item.Order = order);

            Assert.Equal(["a", "c", "b"], items.Select(i => i.Name));
            Assert.Equal([1, 2, 3], items.Select(i => i.Order));
        }

        [Fact]
        public void Moving_past_the_ends_changes_nothing_but_still_repairs_the_numbers()
        {
            var items = Items("a", "b");
            items[0].Order = 7;
            items[1].Order = 9;

            CurriculumService.Swap(items, items[0], -1, (item, order) => item.Order = order);
            CurriculumService.Swap(items, items[1], 1, (item, order) => item.Order = order);

            Assert.Equal(["a", "b"], items.Select(i => i.Name));
            Assert.Equal([1, 2], items.Select(i => i.Order));
        }
    }
}
