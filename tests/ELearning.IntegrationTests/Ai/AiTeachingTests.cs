using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs.Ai;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Codes;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.DTOs.Teaching;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

namespace ELearning.IntegrationTests.Ai
{
    // Module 6 (docs/13: A8–A10): the teacher's material, AI question writing and AI grade suggestions,
    // each taken from the teacher's month. The tests run with the fake AI (no key, fixed answers).
    [Collection(ApiCollection.Name)]
    public class AiTeachingTests
    {
        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public AiTeachingTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateTime Now => _fixture.Clock.GetUtcNow().UtcDateTime;

        private async Task<(CreatedTeacher Teacher, HttpClient Client, ChapterDto Chapter)> TeacherWithChapterAsync()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(client, "/api/chapters", new CreateChapterRequest { Name = "الكهربية", GradeLevel = 1 }));
            return (teacher, client, chapter);
        }

        private async Task GivePackageAsync(CreatedTeacher teacher, int questions, int gradings)
        {
            var owner = await _api.AdminClientAsync();
            var plan = await TestApi.ReadAsync<AiPlanDto>(await TestApi.PostAsync(owner, "/api/admin/ai/plans", new SaveAiPlanRequest
            {
                Name = "اختبار " + Guid.NewGuid().ToString("N")[..8], Price = 100, QuestionsPerMonth = questions, GradingsPerMonth = gradings,
            }));
            var response = await TestApi.PostAsync(owner, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = plan.Id });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        private static Task<AiStatusDto> StatusAsync(HttpClient client) => client.GetAsync("/api/ai/status").ContinueWith(t => TestApi.ReadAsync<AiStatusDto>(t.Result)).Unwrap();

        // ---------- Writing questions ----------

        [Fact]
        public async Task Without_a_package_the_ai_does_not_write_and_manual_work_is_untouched()
        {
            var (_, client, chapter) = await TeacherWithChapterAsync();
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(client, "/api/ai/questions/generate", new GenerateQuestionsRequest { ChapterId = chapter.Id, Count = 3 }), HttpStatusCode.Conflict, "Ai.NoPackage");
        }

        [Fact]
        public async Task The_ai_writes_questions_the_teacher_keeps_some_and_the_month_counts_only_usable_ones()
        {
            var (teacher, client, chapter) = await TeacherWithChapterAsync();
            await GivePackageAsync(teacher, questions: 10, gradings: 10);

            var response = await TestApi.PostAsync(client, "/api/ai/questions/generate", new GenerateQuestionsRequest { ChapterId = chapter.Id, Count = 6, Difficulty = Difficulty.Hard });
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            var preview = await TestApi.ReadAsync<ImportPreviewDto>(response);
            Assert.Equal(6, preview.Ready);
            // A mix of types, all ready to save with the chapter and the difficulty asked for.
            Assert.Equal([QuestionKind.MultipleChoice, QuestionKind.TrueFalse, QuestionKind.Written], preview.Rows.Select(r => r.Type!.Value).Distinct().Order());
            Assert.All(preview.Rows, r => Assert.Equal(Difficulty.Hard, r.Question!.Difficulty));
            Assert.Equal(6, (await StatusAsync(client)).Current!.QuestionsUsed);

            // Nothing is in the bank until the teacher keeps some (the same call as the Word/Excel import).
            var kept = preview.Rows.Take(2).Select(r => r.Question!).ToList();
            var saved = await TestApi.ReadAsync<ImportResultDto>(await TestApi.PostAsync(client, "/api/questions/import", new ImportQuestionsRequest { Questions = kept }));
            Assert.Equal(2, saved.Created);

            // 4 left: asking for 5 is refused, 4 works, then the month's questions are used up.
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(client, "/api/ai/questions/generate", new GenerateQuestionsRequest { ChapterId = chapter.Id, Count = 5 }), HttpStatusCode.Conflict, "Ai.QuestionsUsedUp");
            Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(client, "/api/ai/questions/generate", new GenerateQuestionsRequest { ChapterId = chapter.Id, Count = 4, Type = QuestionKind.TrueFalse })).StatusCode);
            Assert.Equal(10, (await StatusAsync(client)).Current!.QuestionsUsed);
        }

        [Fact]
        public async Task When_the_ai_fails_nothing_is_taken_from_the_month()
        {
            var (teacher, client, chapter) = await TeacherWithChapterAsync();
            await GivePackageAsync(teacher, questions: 10, gradings: 10);
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(client, "/api/ai/questions/generate", new GenerateQuestionsRequest { ChapterId = chapter.Id, Count = 5, Notes = "#fail" }), HttpStatusCode.Conflict, "Ai.Unavailable");
            Assert.Equal(0, (await StatusAsync(client)).Current!.QuestionsUsed);
            Assert.Empty((await StatusAsync(client)).People);
        }

        [Fact]
        public async Task The_teacher_sees_that_an_assistant_used_the_package()
        {
            var (teacher, client, chapter) = await TeacherWithChapterAsync();
            await GivePackageAsync(teacher, questions: 20, gradings: 10);
            var (_, session, assistant) = await _api.CreateAssistantAsync(teacher);
            var assistantClient = _api.WithToken(session.AccessToken);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(assistantClient, "/api/ai/questions/generate", new GenerateQuestionsRequest { ChapterId = chapter.Id, Count = 3 })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(client, "/api/ai/questions/generate", new GenerateQuestionsRequest { ChapterId = chapter.Id, Count = 2 })).StatusCode);

            var people = (await StatusAsync(client)).People;
            Assert.Equal(3, people.Single(p => p.FullName == assistant.FullName).Questions);
            Assert.Equal(2, people.Single(p => p.FullName != assistant.FullName).Questions);
        }

        // ---------- The teacher's material ----------

        [Fact]
        public async Task A_chapter_keeps_one_pdf_of_material_that_can_be_replaced_and_removed()
        {
            var (_, client, chapter) = await TeacherWithChapterAsync();
            HttpContent File(byte[] data, string name)
            {
                var form = new MultipartFormDataContent();
                var file = new ByteArrayContent(data);
                file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                form.Add(file, "file", name);
                return form;
            }

            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/ai/chapters/{chapter.Id}/material", File(Encoding.UTF8.GetBytes("not a pdf"), "x.pdf")), HttpStatusCode.BadRequest, "Ai.MaterialType");
            await TestApi.AssertProblemAsync(await client.GetAsync($"/api/ai/chapters/{chapter.Id}/material"), HttpStatusCode.NotFound, "Ai.MaterialNotFound");

            var pdf = Encoding.ASCII.GetBytes("%PDF-1.4\n%%EOF\n");
            var first = await TestApi.ReadAsync<ChapterMaterialDto>(await client.PostAsync($"/api/ai/chapters/{chapter.Id}/material", File(pdf, "ملزمة الكهربية.pdf")));
            Assert.Equal("ملزمة الكهربية.pdf", first.FileName);
            var second = await TestApi.ReadAsync<ChapterMaterialDto>(await client.PostAsync($"/api/ai/chapters/{chapter.Id}/material", File(pdf, "ملزمة جديدة.pdf")));
            Assert.Equal("ملزمة جديدة.pdf", second.FileName);
            Assert.Equal(pdf, await (await client.GetAsync($"/api/ai/chapters/{chapter.Id}/material/file")).Content.ReadAsByteArrayAsync());

            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/ai/chapters/{chapter.Id}/material")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/ai/chapters/{chapter.Id}/material/file")).StatusCode);
        }

        // ---------- Grade suggestions ----------

        private async Task<(HttpClient Student, ExamSessionDto Session, ExamDto Exam)> ExamHandedInAsync(CreatedTeacher teacher, HttpClient client, ChapterDto chapter, string writtenAnswer)
        {
            var group = await _api.CreateGroupAsync(client);
            var written = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(client, "/api/questions", new SaveQuestionRequest
            {
                ChapterId = chapter.Id, Type = QuestionKind.Written, Difficulty = Difficulty.Medium, Text = "اكتب قانون أوم", ModelAnswer = "V = IR", Points = 4,
            }));
            var choice = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(client, "/api/questions", new SaveQuestionRequest
            {
                ChapterId = chapter.Id, Type = QuestionKind.TrueFalse, Difficulty = Difficulty.Easy, Text = "الأوم وحدة المقاومة", CorrectAnswer = true,
            }));
            var exam = await TestApi.ReadAsync<ExamDto>(await TestApi.PostAsync(client, "/api/exams", new CreateExamRequest
            {
                Title = "امتحان التصحيح", GroupIds = [group.Id], Timing = ExamTimingKind.Window, StartsAt = Now.AddHours(-1), EndsAt = Now.AddHours(1), DurationMinutes = 30,
                Questions = [new ExamQuestionInput { QuestionId = written.Id }, new ExamQuestionInput { QuestionId = choice.Id }],
            }));

            var student = await _api.CreateStudentAsync(client, group.Id);
            await _api.SetPasswordAsync(student.PhoneNumber);
            var login = await _api.LoginStudentAsync(student.PhoneNumber, "phone-" + student.Id);
            if (login.ActiveMembership is null)
            {
                login = await TestApi.ReadAsync<SessionDto>(await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh", new RefreshRequest
                {
                    RefreshToken = login.RefreshToken, DeviceId = "phone-" + student.Id, TenantId = teacher.Tenant.Id,
                }));
            }
            var studentClient = _api.WithToken(login.AccessToken);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.RedeemAsync(studentClient, await _api.NewCodeAsync(CodeKind.FreeWeek))).StatusCode);

            var session = await TestApi.ReadAsync<ExamSessionDto>(await studentClient.PostAsync($"/api/my/exams/{exam.Id}/start", null));
            await studentClient.PutAsJsonAsync($"/api/my/exams/attempts/{session.AttemptId}/answers/{written.Id}", new SaveAnswerRequest { Text = writtenAnswer });
            await studentClient.PutAsJsonAsync($"/api/my/exams/attempts/{session.AttemptId}/answers/{choice.Id}", new SaveAnswerRequest { TrueFalse = true });
            await studentClient.PostAsync($"/api/my/exams/attempts/{session.AttemptId}/submit", null);
            return (studentClient, session, exam);
        }

        [Fact]
        public async Task The_ai_suggests_a_grade_with_a_reason_that_only_the_staff_see_and_a_person_still_grades()
        {
            var (teacher, client, chapter) = await TeacherWithChapterAsync();
            await GivePackageAsync(teacher, questions: 0, gradings: 1);
            var (student, session, exam) = await ExamHandedInAsync(teacher, client, chapter, "القانون هو V = IR");

            var results = await TestApi.ReadAsync<ExamResultsDto>(await client.GetAsync($"/api/exams/{exam.Id}/results"));
            var review = await TestApi.ReadAsync<AttemptReviewDto>(await client.GetAsync($"/api/exams/attempts/{results.Rows.Single().AttemptId}"));
            var written = review.Answers.Single(a => a.Type == QuestionKind.Written);
            var trueFalse = review.Answers.Single(a => a.Type == QuestionKind.TrueFalse);

            // Choices are graded by the platform, not the AI.
            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/ai/suggest/exam/{trueFalse.AnswerId}", null), HttpStatusCode.BadRequest, "Ai.NotForAi");

            var suggestion = await TestApi.ReadAsync<AiSuggestionDto>(await client.PostAsync($"/api/ai/suggest/exam/{written.AnswerId}", null));
            Assert.Equal(4, suggestion.Points);
            Assert.Equal(4, suggestion.MaxPoints);
            Assert.False(string.IsNullOrWhiteSpace(suggestion.Reason));

            // Kept next to the answer for the staff; the answer is still not graded and cannot be approved yet.
            review = await TestApi.ReadAsync<AttemptReviewDto>(await client.GetAsync($"/api/exams/attempts/{review.AttemptId}"));
            written = review.Answers.Single(a => a.Type == QuestionKind.Written);
            Assert.Equal(4, written.AiPoints);
            Assert.Equal(suggestion.Reason, written.AiReason);
            Assert.Null(written.AwardedPoints);
            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/exams/attempts/{review.AttemptId}/approve", null), HttpStatusCode.Conflict, "Homework.StillUngraded");

            // The month had one grading: used up now.
            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/ai/suggest/exam/{written.AnswerId}", null), HttpStatusCode.Conflict, "Ai.GradingsUsedUp");

            // The student never sees the AI's suggestion.
            var mine = await (await student.GetAsync($"/api/my/exams/attempts/{session.AttemptId}")).Content.ReadAsStringAsync();
            Assert.DoesNotContain("aiPoints", mine, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(suggestion.Reason, mine);
            Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsync($"/api/ai/suggest/exam/{written.AnswerId}", null)).StatusCode);
        }
    }
}
