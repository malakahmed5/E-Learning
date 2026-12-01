using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Groups;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Exams;

namespace ELearning.Services.Exams
{
    // E2: an exam written as a PDF. The questions are in the file; the platform keeps only an answer sheet
    // ("question 3: أ / ب / ج / د, the right one is ج"), so grading, approval and the honour board work as for any exam.
    public static class AnswerSheet
    {
        public static readonly string[] Letters = ["أ", "ب", "ج", "د", "هـ", "و"];

        public static Error? Check(IReadOnlyList<AnswerSheetItemInput> items)
        {
            if (items.Count == 0)
                return ExamErrors.AnswerSheetNeeded;
            for (var index = 0; index < items.Count; index++)
            {
                var item = items[index];
                var fine = item.Type switch
                {
                    QuestionKind.MultipleChoice => item.CorrectChoice is not null && item.CorrectChoice >= 1 && item.CorrectChoice <= item.ChoiceCount,
                    QuestionKind.TrueFalse => item.CorrectAnswer is not null,
                    QuestionKind.Written or QuestionKind.Photo => true,
                    _ => false,
                };
                if (!fine)
                    return ExamErrors.AnswerSheetItem(index + 1);
            }
            return null;
        }

        // One hidden question per box, named "سؤال 1", "سؤال 2"... in the order of the PDF.
        public static List<Question> Build(IReadOnlyList<AnswerSheetItemInput> items, GradeLevel grade)
        {
            var questions = new List<Question>();
            for (var index = 0; index < items.Count; index++)
            {
                var item = items[index];
                var type = (QuestionType)item.Type;
                var question = new Question
                {
                    GradeLevel = grade,
                    ChapterId = null,
                    IsAnswerSheet = true,
                    Type = type,
                    Difficulty = QuestionDifficulty.Medium,
                    Text = $"سؤال {index + 1}",
                    Points = item.Points,
                    CorrectAnswer = type == QuestionType.TrueFalse ? item.CorrectAnswer : null,
                    ModelAnswer = type is QuestionType.Written or QuestionType.Photo && !string.IsNullOrWhiteSpace(item.ModelAnswer) ? item.ModelAnswer.Trim() : null,
                };
                if (type == QuestionType.MultipleChoice)
                {
                    for (var choice = 1; choice <= item.ChoiceCount; choice++)
                        question.Choices.Add(new QuestionChoice { Text = Letters[choice - 1], IsCorrect = choice == item.CorrectChoice, SortOrder = choice });
                }
                questions.Add(question);
            }
            return questions;
        }

        // A PDF file starts with "%PDF-" (a few bytes of junk before it are allowed by readers; we allow up to 1 KB).
        public static bool IsPdf(byte[] data)
        {
            var limit = Math.Min(data.Length - 5, 1024);
            for (var start = 0; start <= limit; start++)
            {
                if (data[start] == '%' && data[start + 1] == 'P' && data[start + 2] == 'D' && data[start + 3] == 'F' && data[start + 4] == '-')
                    return true;
            }
            return false;
        }
    }
}
