using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Codes;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.DTOs.Teaching;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

namespace ELearning.IntegrationTests.Exams
{
    // Module 5, phase 3b (docs/12: E2): questions from Word / Excel, and exams written as a PDF with an answer sheet.
    [Collection(ApiCollection.Name)]
    public class ImportAndPaperTests
    {
        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public ImportAndPaperTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateTime Now => _fixture.Clock.GetUtcNow().UtcDateTime;

        private static readonly byte[] SamplePdf = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj << /Type /Catalog >> endobj\ntrailer << /Root 1 0 R >>\n%%EOF\n");

        private static MultipartFormDataContent FileForm(byte[] data, string fileName, params (string Name, string Value)[] fields)
        {
            var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(data);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", fileName);
            foreach (var (name, value) in fields)
                form.Add(new StringContent(value), name);
            return form;
        }

        private async Task<(CreatedTeacher Teacher, HttpClient Client, GroupDto Group, ChapterDto Chapter)> SetupAsync()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await _api.CreateGroupAsync(client);
            var chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(client, "/api/chapters", new CreateChapterRequest { Name = "الكهربية", GradeLevel = 1 }));
            chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(client, $"/api/chapters/{chapter.Id}/topics", new SaveTopicRequest { Name = "قانون أوم" }));
            return (teacher, client, group, chapter);
        }

        // ---------- Import ----------

        [Fact]
        public async Task A_word_style_file_is_previewed_with_its_problems_then_the_kept_questions_are_saved_together()
        {
            var (_, client, _, chapter) = await SetupAsync();
            var text =
                "1) وحدة المقاومة\nأ) فولت\nب) أوم\nالإجابة: ب\nالموضوع: قانون أوم\n\n" +
                "2) المقاومة تزيد بزيادة الطول\nالإجابة: صح\n\n" +
                "3) سؤال ناقص\nأ) واحد\nب) اتنين\n\n" +
                "4) سؤال في موضوع مش موجود\nالإجابة: غلط\nالموضوع: الضوء\n";

            var response = await client.PostAsync("/api/questions/import/preview", FileForm(Encoding.UTF8.GetBytes(text), "questions.txt", ("chapterId", chapter.Id.ToString()), ("difficulty", "1"), ("points", "2")));
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            var preview = await TestApi.ReadAsync<ImportPreviewDto>(response);
            Assert.Equal(4, preview.Rows.Count);
            Assert.Equal(2, preview.Ready);
            Assert.Equal(chapter.Topics.Single().Id, preview.Rows[0].Question!.TopicId);
            Assert.Equal(Difficulty.Easy, preview.Rows[0].Question!.Difficulty);
            Assert.Equal(2, preview.Rows[1].Question!.Points);
            Assert.Contains("AnswerMissing", preview.Rows[2].Problems);
            Assert.Contains("TopicUnknown", preview.Rows[3].Problems);

            // Previewing saved nothing.
            var bank = await TestApi.ReadAsync<PaginatedResult<QuestionDto>>(await client.GetAsync($"/api/questions?chapterId={chapter.Id}"));
            Assert.Equal(0, bank.Count);

            var saved = await TestApi.ReadAsync<ImportResultDto>(await TestApi.PostAsync(client, "/api/questions/import", new ImportQuestionsRequest
            {
                Questions = preview.Rows.Where(r => r.Question is not null).Select(r => r.Question!).ToList(),
            }));
            Assert.Equal(2, saved.Created);
            bank = await TestApi.ReadAsync<PaginatedResult<QuestionDto>>(await client.GetAsync($"/api/questions?chapterId={chapter.Id}"));
            Assert.Equal(2, bank.Count);
        }

        [Fact]
        public async Task The_excel_template_can_be_downloaded_and_imported_back()
        {
            var (_, client, _, chapter) = await SetupAsync();
            var template = await client.GetAsync("/api/questions/import/template?format=xlsx");
            Assert.Equal(HttpStatusCode.OK, template.StatusCode);
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", template.Content.Headers.ContentType?.MediaType);
            var word = await client.GetAsync("/api/questions/import/template?format=docx");
            Assert.Equal("application/vnd.openxmlformats-officedocument.wordprocessingml.document", word.Content.Headers.ContentType?.MediaType);

            var preview = await TestApi.ReadAsync<ImportPreviewDto>(await client.PostAsync("/api/questions/import/preview",
                FileForm(await template.Content.ReadAsByteArrayAsync(), "my questions.xlsx", ("chapterId", chapter.Id.ToString()))));
            Assert.Equal(3, preview.Ready);
            Assert.Equal([2, 3, 4], preview.Rows.Select(r => r.Row));
        }

        [Fact]
        public async Task Wrong_files_and_a_bad_question_in_the_list_are_refused()
        {
            var (_, client, _, chapter) = await SetupAsync();
            await TestApi.AssertProblemAsync(await client.PostAsync("/api/questions/import/preview", FileForm([1, 2, 3, 4], "photo.png", ("chapterId", chapter.Id.ToString()))), HttpStatusCode.BadRequest, "Exams.ImportFileType");
            await TestApi.AssertProblemAsync(await client.PostAsync("/api/questions/import/preview", FileForm(Encoding.UTF8.GetBytes("\n\n"), "empty.txt", ("chapterId", chapter.Id.ToString()))), HttpStatusCode.BadRequest, "Exams.ImportEmpty");
            await TestApi.AssertProblemAsync(await client.PostAsync("/api/questions/import/preview", FileForm(Encoding.UTF8.GetBytes("1) x\n"), "q.txt", ("chapterId", "999999"))), HttpStatusCode.NotFound, "Exams.ChapterNotFound");

            // All or nothing: the good question is not saved either.
            var response = await TestApi.PostAsync(client, "/api/questions/import", new ImportQuestionsRequest
            {
                Questions =
                [
                    new SaveQuestionRequest { ChapterId = chapter.Id, Type = QuestionKind.TrueFalse, Difficulty = Difficulty.Easy, Text = "سؤال سليم", CorrectAnswer = true },
                    new SaveQuestionRequest { ChapterId = chapter.Id, Type = QuestionKind.MultipleChoice, Difficulty = Difficulty.Easy, Text = "اختيار من غير إجابة", Choices = [new() { Text = "أ" }, new() { Text = "ب" }] },
                ],
            });
            await TestApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Exams.ChoicesNeeded");
            var bank = await TestApi.ReadAsync<PaginatedResult<QuestionDto>>(await client.GetAsync($"/api/questions?chapterId={chapter.Id}"));
            Assert.Equal(0, bank.Count);
        }

        [Fact]
        public async Task A_student_cannot_import_questions()
        {
            var (teacher, _, group, chapter) = await SetupAsync();
            var (_, student) = await _api.NewLoggedInStudentAsync(teacher);
            Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsync("/api/questions/import/preview", FileForm(Encoding.UTF8.GetBytes("1) x\nالإجابة: صح"), "q.txt", ("chapterId", chapter.Id.ToString())))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsync("/api/exams/papers", FileForm(SamplePdf, "exam.pdf"))).StatusCode);
            _ = group;
        }

        // ---------- PDF exam ----------

        private async Task<HttpClient> StudentAsync(CreatedTeacher teacher, HttpClient staff, int groupId)
        {
            var student = await _api.CreateStudentAsync(staff, groupId);
            await _api.SetPasswordAsync(student.PhoneNumber);
            var session = await _api.LoginStudentAsync(student.PhoneNumber, "phone-" + student.Id);
            if (session.ActiveMembership is null)
            {
                session = await TestApi.ReadAsync<SessionDto>(await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh", new RefreshRequest
                {
                    RefreshToken = session.RefreshToken, DeviceId = "phone-" + student.Id, TenantId = teacher.Tenant.Id,
                }));
            }
            var client = _api.WithToken(session.AccessToken);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.RedeemAsync(client, await _api.NewCodeAsync(CodeKind.FreeWeek))).StatusCode);
            return client;
        }

        private CreateExamRequest PaperExam(GroupDto group, int paperId) => new()
        {
            Title = "امتحان الـ PDF",
            GroupIds = [group.Id],
            Timing = ExamTimingKind.Window,
            StartsAt = Now.AddHours(-1),
            EndsAt = Now.AddHours(1),
            DurationMinutes = 30,
            ShuffleQuestions = true,
            ShuffleChoices = true,
            PaperId = paperId,
            AnswerSheet =
            [
                new AnswerSheetItemInput { Type = QuestionKind.MultipleChoice, ChoiceCount = 4, CorrectChoice = 3, Points = 2 },
                new AnswerSheetItemInput { Type = QuestionKind.TrueFalse, CorrectAnswer = false, Points = 1 },
                new AnswerSheetItemInput { Type = QuestionKind.Written, ModelAnswer = "V = IR", Points = 3 },
            ],
        };

        [Fact]
        public async Task Only_a_real_pdf_is_taken_and_the_answer_sheet_needs_its_answers()
        {
            var (_, client, group, _) = await SetupAsync();
            await TestApi.AssertProblemAsync(await client.PostAsync("/api/exams/papers", FileForm(Encoding.UTF8.GetBytes("<html>not a pdf</html>"), "exam.pdf")), HttpStatusCode.BadRequest, "Exam.PaperType");

            var paper = await TestApi.ReadAsync<UploadedImageDto>(await client.PostAsync("/api/exams/papers", FileForm(SamplePdf, "exam.pdf")));
            var missing = PaperExam(group, paper.Id);
            missing.AnswerSheet[1].CorrectAnswer = null;
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(client, "/api/exams", missing), HttpStatusCode.BadRequest, "Exam.AnswerSheetItem");

            var mixed = PaperExam(group, paper.Id);
            mixed.Questions = [new ExamQuestionInput { QuestionId = 1 }];
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(client, "/api/exams", mixed), HttpStatusCode.BadRequest, "Exam.QuestionsOrRules");

            await TestApi.AssertProblemAsync(await TestApi.PostAsync(client, "/api/exams", PaperExam(group, 999999)), HttpStatusCode.NotFound, "Exam.PaperNotFound");

            // One PDF belongs to one exam.
            Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(client, "/api/exams", PaperExam(group, paper.Id))).StatusCode);
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(client, "/api/exams", PaperExam(group, paper.Id)), HttpStatusCode.NotFound, "Exam.PaperNotFound");
        }

        [Fact]
        public async Task A_student_reads_the_pdf_fills_the_answer_sheet_in_order_and_is_graded_like_any_exam()
        {
            var (teacher, client, group, chapter) = await SetupAsync();
            var paper = await TestApi.ReadAsync<UploadedImageDto>(await client.PostAsync("/api/exams/papers", FileForm(SamplePdf, "الامتحان.pdf")));
            var created = await TestApi.PostAsync(client, "/api/exams", PaperExam(group, paper.Id));
            Assert.True(created.StatusCode == HttpStatusCode.OK, await created.Content.ReadAsStringAsync());
            var exam = await TestApi.ReadAsync<ExamDto>(created);
            Assert.True(exam.HasPaper);
            Assert.False(exam.ShuffleQuestions);
            Assert.Equal(3, exam.QuestionCount);
            Assert.Equal(6, exam.MaxScore);

            // The answer-sheet boxes are not bank questions.
            var bank = await TestApi.ReadAsync<PaginatedResult<QuestionDto>>(await client.GetAsync("/api/questions?pageSize=100"));
            Assert.DoesNotContain(bank.Data, q => q.Text.StartsWith("سؤال "));

            var staffPaper = await client.GetAsync($"/api/exams/{exam.Id}/paper");
            Assert.Equal("application/pdf", staffPaper.Content.Headers.ContentType?.MediaType);
            Assert.Equal(SamplePdf, await staffPaper.Content.ReadAsByteArrayAsync());

            var student = await StudentAsync(teacher, client, group.Id);
            var session = await TestApi.ReadAsync<ExamSessionDto>(await student.PostAsync($"/api/my/exams/{exam.Id}/start", null));
            Assert.True(session.HasPaper);
            Assert.Equal(["سؤال 1", "سؤال 2", "سؤال 3"], session.Questions.Select(q => q.Text));
            Assert.Equal(["أ", "ب", "ج", "د"], session.Questions[0].Choices.Select(c => c.Text));
            Assert.Equal(SamplePdf, await (await student.GetAsync($"/api/my/exams/attempts/{session.AttemptId}/paper")).Content.ReadAsByteArrayAsync());

            await student.PutAsJsonAsync($"/api/my/exams/attempts/{session.AttemptId}/answers/{session.Questions[0].QuestionId}", new SaveAnswerRequest { ChoiceNumber = 3 });
            await student.PutAsJsonAsync($"/api/my/exams/attempts/{session.AttemptId}/answers/{session.Questions[1].QuestionId}", new SaveAnswerRequest { TrueFalse = true });
            await student.PutAsJsonAsync($"/api/my/exams/attempts/{session.AttemptId}/answers/{session.Questions[2].QuestionId}", new SaveAnswerRequest { Text = "V = IR" });
            await student.PostAsync($"/api/my/exams/attempts/{session.AttemptId}/submit", null);

            var results = await TestApi.ReadAsync<ExamResultsDto>(await client.GetAsync($"/api/exams/{exam.Id}/results"));
            var review = await TestApi.ReadAsync<AttemptReviewDto>(await client.GetAsync($"/api/exams/attempts/{results.Rows.Single().AttemptId}"));
            Assert.Equal(2, review.Answers[0].AwardedPoints);
            Assert.Equal(0, review.Answers[1].AwardedPoints);
            await client.PutAsJsonAsync($"/api/exams/answers/{review.Answers[2].AnswerId}/grade", new GradeAnswerRequest { Points = 3 });
            var approved = await TestApi.ReadAsync<AttemptReviewDto>(await client.PostAsync($"/api/exams/attempts/{review.AttemptId}/approve", null));
            Assert.Equal(5, approved.Score);

            // Another student cannot read this attempt's PDF.
            var other = await StudentAsync(teacher, client, group.Id);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/my/exams/attempts/{session.AttemptId}/paper")).StatusCode);
            _ = chapter;
        }

        [Fact]
        public async Task Deleting_an_unstarted_pdf_exam_removes_its_answer_sheet_and_file()
        {
            var (_, client, group, _) = await SetupAsync();
            var paper = await TestApi.ReadAsync<UploadedImageDto>(await client.PostAsync("/api/exams/papers", FileForm(SamplePdf, "exam.pdf")));
            var exam = await TestApi.ReadAsync<ExamDto>(await TestApi.PostAsync(client, "/api/exams", PaperExam(group, paper.Id)));
            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/exams/{exam.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/exams/{exam.Id}/paper")).StatusCode);
            // The file is gone: a new exam cannot use it.
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(client, "/api/exams", PaperExam(group, paper.Id)), HttpStatusCode.NotFound, "Exam.PaperNotFound");
        }
    }
}
