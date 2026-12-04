using System.Text;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Groups;
using ELearning.Services.Exams;
using ELearning.Shared.DTOs.Exams;

namespace ELearning.UnitTests.Exams
{
    // Module 5, phase 3b (docs/12: E2): reading questions from Word, Excel, CSV and text, and the PDF answer sheet.
    public class QuestionImportTests
    {
        private static List<QuestionImport.RawQuestion> ReadText(string text)
        {
            return QuestionImport.Read("questions.txt", Encoding.UTF8.GetBytes(text))!;
        }

        private static SaveQuestionRequest Ready(QuestionImport.RawQuestion raw)
        {
            var converted = QuestionImport.Convert(raw, chapterId: 7, Difficulty.Medium, defaultPoints: 1);
            Assert.True(converted.Problems.Count == 0, string.Join(",", converted.Problems));
            return converted.Request!;
        }

        [Fact]
        public void Word_style_text_gives_choices_the_right_answer_and_the_optional_lines()
        {
            var questions = ReadText(
                "امتحان الفصل الأول\n\n" +
                "1) لو الجهد 12 فولت والمقاومة 3 أوم، التيار يساوي\n" +
                "أ) 2 أمبير\nب) 4 أمبير\nج) 36 أمبير\n" +
                "الإجابة: ب\nالصعوبة: سهل\nالدرجة: ٢\n" +
                "2) المقاومة تزيد بزيادة طول السلك\nالإجابة: صح\n" +
                "3) علل: تقل شدة التيار بزيادة المقاومة\nالإجابة النموذجية: لأن التيار يتناسب عكسيًا\nالموضوع: قانون أوم\n");

            // The title line has no number, so it is not a question.
            Assert.Equal(3, questions.Count);

            var mcq = Ready(questions[0]);
            Assert.Equal(QuestionKind.MultipleChoice, mcq.Type);
            Assert.Equal("لو الجهد 12 فولت والمقاومة 3 أوم، التيار يساوي", mcq.Text);
            Assert.Equal(["2 أمبير", "4 أمبير", "36 أمبير"], mcq.Choices.Select(c => c.Text));
            Assert.True(mcq.Choices[1].IsCorrect);
            Assert.Equal(Difficulty.Easy, mcq.Difficulty);
            Assert.Equal(2, mcq.Points);
            Assert.Equal(7, mcq.ChapterId);

            var trueFalse = Ready(questions[1]);
            Assert.Equal(QuestionKind.TrueFalse, trueFalse.Type);
            Assert.True(trueFalse.CorrectAnswer);

            var written = Ready(questions[2]);
            Assert.Equal(QuestionKind.Written, written.Type);
            Assert.Equal("لأن التيار يتناسب عكسيًا", written.ModelAnswer);
            Assert.Equal("قانون أوم", QuestionImport.Convert(questions[2], 7, Difficulty.Medium, 1).Topic);
        }

        [Fact]
        public void A_star_marks_the_right_choice_and_a_photo_question_can_be_asked_for()
        {
            var questions = ReadText("س1: وحدة المقاومة\na) فولت\n*b) أوم\nc) أمبير\n\nس2: ارسم الدائرة\nالنوع: صورة\n");
            var mcq = Ready(questions[0]);
            Assert.True(mcq.Choices[1].IsCorrect);
            Assert.Equal(QuestionKind.Photo, Ready(questions[1]).Type);
        }

        [Fact]
        public void Problems_are_reported_per_question_instead_of_failing_the_file()
        {
            var questions = ReadText("1) سؤال من غير إجابة\nأ) واحد\nب) اتنين\n\n2) سؤال باختيار واحد\nأ) بس\nالإجابة: أ\n\n3) صح ولا غلط\nالنوع: صح وغلط\nالإجابة: يمكن\n\n4) درجة غلط\nالدرجة: 500\n");
            Assert.Contains("AnswerMissing", QuestionImport.Convert(questions[0], 1, Difficulty.Easy, 1).Problems);
            Assert.Contains("ChoicesCount", QuestionImport.Convert(questions[1], 1, Difficulty.Easy, 1).Problems);
            Assert.Contains("TrueFalseAnswer", QuestionImport.Convert(questions[2], 1, Difficulty.Easy, 1).Problems);
            Assert.Contains("PointsInvalid", QuestionImport.Convert(questions[3], 1, Difficulty.Easy, 1).Problems);
            Assert.All(questions, q => Assert.Null(QuestionImport.Convert(q, 1, Difficulty.Easy, 1).Request));
        }

        [Fact]
        public void The_right_choice_can_be_a_number_a_letter_or_the_choice_text()
        {
            string[] choices = ["فولت", "أوم", "أمبير", "وات"];
            Assert.Equal(1, QuestionImport.ParseChoice("2", choices));
            Assert.Equal(1, QuestionImport.ParseChoice("٢", choices));
            Assert.Equal(1, QuestionImport.ParseChoice("ب", choices));
            Assert.Equal(0, QuestionImport.ParseChoice("أ", choices));
            Assert.Equal(0, QuestionImport.ParseChoice("ا", choices));
            Assert.Equal(2, QuestionImport.ParseChoice("c", choices));
            Assert.Equal(1, QuestionImport.ParseChoice("ب) أوم", choices));
            Assert.Equal(3, QuestionImport.ParseChoice("وات", choices));
            Assert.Null(QuestionImport.ParseChoice("9", choices));
            Assert.Null(QuestionImport.ParseChoice("كيلو", choices));
        }

        [Theory]
        [InlineData("صح", true)]
        [InlineData("صحيح", true)]
        [InlineData("TRUE", true)]
        [InlineData("✓", true)]
        [InlineData("غلط", false)]
        [InlineData("خطأ", false)]
        [InlineData("false", false)]
        [InlineData("ممكن", null)]
        public void True_and_false_are_read_in_the_usual_ways(string text, bool? expected)
        {
            Assert.Equal(expected, QuestionImport.ParseTrueFalse(text));
        }

        [Fact]
        public void Csv_rows_follow_the_template_columns_and_the_title_row_is_skipped()
        {
            var csv = string.Join(",", QuestionImport.Columns) + "\r\n" +
                      "اختيار من متعدد,\"التيار، بالأمبير\",1,2,3,,,,3,,صعب,4,\r\n" +
                      ",,,,,,,,,,,,\r\n" +
                      "صح وغلط,الأرض كروية,,,,,,,صح,,,,\r\n";
            var questions = QuestionImport.Read("q.csv", Encoding.UTF8.GetBytes(csv))!;
            Assert.Equal(2, questions.Count);
            Assert.Equal(2, questions[0].Row);
            var mcq = Ready(questions[0]);
            Assert.Equal("التيار، بالأمبير", mcq.Text);
            Assert.True(mcq.Choices[2].IsCorrect);
            Assert.Equal(Difficulty.Hard, mcq.Difficulty);
            Assert.Equal(4, mcq.Points);
            Assert.True(Ready(questions[1]).CorrectAnswer);
        }

        [Fact]
        public void A_csv_saved_by_arabic_excel_in_windows_1256_is_still_read()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var bytes = Encoding.GetEncoding(1256).GetBytes("النوع;السؤال\r\nصح وغلط;الشمس نجم;;;;;;;صح\r\n");
            var questions = QuestionImport.Read("q.csv", bytes)!;
            Assert.Equal("الشمس نجم", Assert.Single(questions).Text);
        }

        [Fact]
        public void The_excel_template_reads_back_as_its_three_examples()
        {
            var template = QuestionImport.ExcelTemplate();
            Assert.Equal(QuestionImport.FileKind.Excel, QuestionImport.KindOf("anything.bin", template));
            var questions = QuestionImport.Read("questions-template.xlsx", template)!;
            Assert.Equal(3, questions.Count);
            Assert.Equal(QuestionKind.MultipleChoice, Ready(questions[0]).Type);
            Assert.Equal(QuestionKind.TrueFalse, Ready(questions[1]).Type);
            Assert.Equal(QuestionKind.Written, Ready(questions[2]).Type);
            Assert.Equal(2, Ready(questions[2]).Points);
        }

        [Fact]
        public void The_word_template_reads_back_as_its_four_examples()
        {
            var template = QuestionImport.WordTemplate();
            Assert.Equal(QuestionImport.FileKind.Word, QuestionImport.KindOf("x", template));
            var questions = QuestionImport.Read("questions-template.docx", template)!;
            Assert.Equal(4, questions.Count);
            Assert.Equal([QuestionKind.MultipleChoice, QuestionKind.TrueFalse, QuestionKind.Written, QuestionKind.Photo], questions.Select(q => Ready(q).Type));
            Assert.True(Ready(questions[0]).Choices[1].IsCorrect);
        }

        [Fact]
        public void A_file_that_is_not_a_question_file_is_refused()
        {
            Assert.Null(QuestionImport.Read("photo.png", [0x89, 0x50, 0x4E, 0x47, 1, 2, 3]));
            Assert.Null(QuestionImport.Read("broken.xlsx", [(byte)'P', (byte)'K', 3, 4, 5, 6, 7]));
        }

        [Fact]
        public void A_file_that_unzips_to_something_huge_is_refused_instead_of_filling_the_memory()
        {
            // A document part bigger than the limit: built by writing zeros, which compress to almost nothing.
            using var bomb = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(bomb, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
            {
                using var stream = zip.CreateEntry("word/document.xml", System.IO.Compression.CompressionLevel.Optimal).Open();
                var zeros = new byte[1024 * 1024];
                for (var i = 0; i < QuestionImport.MaxUnzippedBytes / zeros.Length + 1; i++)
                    stream.Write(zeros);
            }
            Assert.True(bomb.Length < QuestionImport.MaxFileBytes);
            Assert.Null(QuestionImport.Read("bomb.docx", bomb.ToArray()));
        }

        // ---------- The answer sheet of a PDF exam ----------

        [Fact]
        public void The_answer_sheet_needs_the_right_answer_of_every_choice_and_true_false_box()
        {
            Assert.Equal("Exam.AnswerSheetNeeded", AnswerSheet.Check([])!.Code);
            Assert.Null(AnswerSheet.Check([
                new AnswerSheetItemInput { Type = QuestionKind.MultipleChoice, ChoiceCount = 4, CorrectChoice = 3 },
                new AnswerSheetItemInput { Type = QuestionKind.TrueFalse, CorrectAnswer = false },
                new AnswerSheetItemInput { Type = QuestionKind.Written },
            ]));
            Assert.Equal("Exam.AnswerSheetItem", AnswerSheet.Check([new AnswerSheetItemInput { Type = QuestionKind.MultipleChoice, ChoiceCount = 3, CorrectChoice = 4 }])!.Code);
            Assert.Equal("Exam.AnswerSheetItem", AnswerSheet.Check([new AnswerSheetItemInput { Type = QuestionKind.TrueFalse }])!.Code);
        }

        [Fact]
        public void The_answer_sheet_becomes_hidden_numbered_questions_with_lettered_choices()
        {
            var questions = AnswerSheet.Build([
                new AnswerSheetItemInput { Type = QuestionKind.MultipleChoice, ChoiceCount = 4, CorrectChoice = 3, Points = 2 },
                new AnswerSheetItemInput { Type = QuestionKind.Photo, ModelAnswer = "  الرسم  " },
            ], GradeLevel.FirstSecondary);

            Assert.All(questions, q => Assert.True(q.IsAnswerSheet));
            Assert.All(questions, q => Assert.Null(q.ChapterId));
            Assert.Equal(["سؤال 1", "سؤال 2"], questions.Select(q => q.Text));
            Assert.Equal(["أ", "ب", "ج", "د"], questions[0].Choices.Select(c => c.Text));
            Assert.True(questions[0].Choices.ElementAt(2).IsCorrect);
            Assert.Equal(2, questions[0].Points);
            Assert.Equal(QuestionType.Photo, questions[1].Type);
            Assert.Equal("الرسم", questions[1].ModelAnswer);
        }

        [Fact]
        public void Only_real_pdf_files_are_taken()
        {
            Assert.True(AnswerSheet.IsPdf(Encoding.ASCII.GetBytes("%PDF-1.7\n...")));
            Assert.False(AnswerSheet.IsPdf(Encoding.ASCII.GetBytes("<html><body>not a pdf</body></html>")));
            Assert.False(AnswerSheet.IsPdf([0x89, 0x50, 0x4E, 0x47, 0, 0, 0]));
        }
    }
}
