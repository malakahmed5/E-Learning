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
    // Module 6 (docs/13: A11–A15): the chatbot. Runs with the fake AI.
    [Collection(ApiCollection.Name)]
    public class ChatTests
    {
        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public ChatTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateTime Now => _fixture.Clock.GetUtcNow().UtcDateTime;

        private sealed record Setup(CreatedTeacher Teacher, HttpClient Client, GroupDto Group, ChapterDto Chapter);

        private async Task<Setup> SetupAsync(int gradings = 50, bool booklet = true)
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await _api.CreateGroupAsync(client);
            var chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(client, "/api/chapters", new CreateChapterRequest { Name = "الكهربية", GradeLevel = 1 }));
            if (booklet)
            {
                var form = new MultipartFormDataContent();
                var file = new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF-1.4\n%%EOF\n"));
                file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                form.Add(file, "file", "ملزمة.pdf");
                Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/ai/chapters/{chapter.Id}/material", form)).StatusCode);
            }
            var owner = await _api.AdminClientAsync();
            var plan = await TestApi.ReadAsync<AiPlanDto>(await TestApi.PostAsync(owner, "/api/admin/ai/plans", new SaveAiPlanRequest
            {
                Name = "شات " + Guid.NewGuid().ToString("N")[..8], Price = 1, QuestionsPerMonth = 0, GradingsPerMonth = gradings,
            }));
            await TestApi.PostAsync(owner, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = plan.Id });
            return new Setup(teacher, client, group, chapter);
        }

        private async Task<(StudentDto Student, HttpClient Client)> StudentAsync(Setup setup)
        {
            var student = await _api.CreateStudentAsync(setup.Client, setup.Group.Id);
            await _api.SetPasswordAsync(student.PhoneNumber);
            var login = await _api.LoginStudentAsync(student.PhoneNumber, "phone-" + student.Id);
            if (login.ActiveMembership is null)
            {
                login = await TestApi.ReadAsync<SessionDto>(await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh", new RefreshRequest
                {
                    RefreshToken = login.RefreshToken, DeviceId = "phone-" + student.Id, TenantId = setup.Teacher.Tenant.Id,
                }));
            }
            var client = _api.WithToken(login.AccessToken);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.RedeemAsync(client, await _api.NewCodeAsync(CodeKind.FreeWeek))).StatusCode);
            return (student, client);
        }

        [Fact]
        public async Task A_student_asks_about_a_chapter_with_a_booklet_and_each_answer_takes_one_grading()
        {
            var setup = await SetupAsync();
            var (_, student) = await StudentAsync(setup);

            var home = await TestApi.ReadAsync<ChatHomeDto>(await student.GetAsync("/api/my/chat"));
            Assert.Equal(20, home.DailyLimit);
            Assert.Equal(setup.Chapter.Id, Assert.Single(home.Chapters).ChapterId);

            var thread = await TestApi.ReadAsync<ChatThreadDto>(await TestApi.PostAsync(student, "/api/my/chat/threads", new StartChatRequest { Kind = "Lesson", ChapterId = setup.Chapter.Id }));
            var answered = await TestApi.ReadAsync<ChatThreadDto>(await TestApi.PostAsync(student, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "يعني إيه مقاومة؟" }));
            Assert.Equal(2, answered.Messages.Count);
            Assert.True(answered.Messages[0].FromUser);
            Assert.Contains("ملزمة.pdf", answered.Messages[1].Text);

            var status = await TestApi.ReadAsync<AiStatusDto>(await setup.Client.GetAsync("/api/ai/status"));
            Assert.Equal(1, status.Current!.GradingsUsed);
            // A15: students show as one line with no names.
            var students = Assert.Single(status.People, p => p.IsStudents);
            Assert.Equal(1, students.Gradings);
            Assert.Equal("", students.FullName);
        }

        [Fact]
        public async Task The_daily_limit_set_by_the_teacher_stops_the_student_for_the_day()
        {
            var setup = await SetupAsync();
            Assert.Equal(HttpStatusCode.OK, (await setup.Client.PutAsJsonAsync("/api/ai/chat/settings", new ChatSettingsDto { DailyLimit = 2 })).StatusCode);
            var (_, student) = await StudentAsync(setup);
            var thread = await TestApi.ReadAsync<ChatThreadDto>(await TestApi.PostAsync(student, "/api/my/chat/threads", new StartChatRequest { Kind = "Lesson", ChapterId = setup.Chapter.Id }));

            Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(student, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "سؤال 1" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(student, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "سؤال 2" })).StatusCode);
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(student, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "سؤال 3" }), HttpStatusCode.Conflict, "Chat.DailyLimit");
            Assert.Equal(2, (await TestApi.ReadAsync<ChatHomeDto>(await student.GetAsync("/api/my/chat"))).UsedToday);

            // The next day in Egypt the student can ask again.
            _fixture.Clock.Offset = TimeSpan.FromDays(1);
            try
            {
                Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(student, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "سؤال بكرة" })).StatusCode);
            }
            finally
            {
                _fixture.Clock.Offset = TimeSpan.Zero;
            }
        }

        [Fact]
        public async Task Without_a_booklet_or_with_the_package_used_up_the_student_is_told_why_and_a_failure_costs_nothing()
        {
            var noBooklet = await SetupAsync(booklet: false);
            var (_, first) = await StudentAsync(noBooklet);
            Assert.Empty((await TestApi.ReadAsync<ChatHomeDto>(await first.GetAsync("/api/my/chat"))).Chapters);
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(first, "/api/my/chat/threads", new StartChatRequest { Kind = "Lesson", ChapterId = noBooklet.Chapter.Id }), HttpStatusCode.Conflict, "Chat.NoBooklet");

            var small = await SetupAsync(gradings: 1);
            var (_, second) = await StudentAsync(small);
            var thread = await TestApi.ReadAsync<ChatThreadDto>(await TestApi.PostAsync(second, "/api/my/chat/threads", new StartChatRequest { Kind = "Lesson", ChapterId = small.Chapter.Id }));
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(second, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "#fail" }), HttpStatusCode.Conflict, "Ai.Unavailable");
            var afterFailure = await TestApi.ReadAsync<ChatThreadDto>(await second.GetAsync($"/api/my/chat/threads/{thread.Id}"));
            Assert.Empty(afterFailure.Messages);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(second, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "سؤال" })).StatusCode);
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(second, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "سؤال تاني" }), HttpStatusCode.Conflict, "Ai.GradingsUsedUp");
        }

        [Fact]
        public async Task Conversations_are_private_to_their_owner()
        {
            var setup = await SetupAsync();
            var (_, first) = await StudentAsync(setup);
            var (_, second) = await StudentAsync(setup);
            var thread = await TestApi.ReadAsync<ChatThreadDto>(await TestApi.PostAsync(first, "/api/my/chat/threads", new StartChatRequest { Kind = "Lesson", ChapterId = setup.Chapter.Id }));
            await TestApi.PostAsync(first, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "سؤال خاص" });

            await TestApi.AssertProblemAsync(await second.GetAsync($"/api/my/chat/threads/{thread.Id}"), HttpStatusCode.NotFound, "Chat.ThreadNotFound");
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(second, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "x" }), HttpStatusCode.NotFound, "Chat.ThreadNotFound");
            Assert.Empty((await TestApi.ReadAsync<ChatHomeDto>(await second.GetAsync("/api/my/chat"))).Threads);

            // A15: the teacher cannot open a student's conversation, even by its number.
            await TestApi.AssertProblemAsync(await setup.Client.GetAsync($"/api/ai/chat/threads/{thread.Id}"), HttpStatusCode.NotFound, "Chat.ThreadNotFound");
            Assert.Equal(HttpStatusCode.Forbidden, (await setup.Client.GetAsync($"/api/my/chat/threads/{thread.Id}")).StatusCode);
            // A student cannot start the teacher's helper.
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(first, "/api/my/chat/threads", new StartChatRequest { Kind = "TeacherHelper" }), HttpStatusCode.BadRequest, "Chat.WrongKind");
            // Only the teacher sets the limit.
            Assert.Equal(HttpStatusCode.Forbidden, (await first.PutAsJsonAsync("/api/ai/chat/settings", new ChatSettingsDto { DailyLimit = 500 })).StatusCode);
        }

        [Fact]
        public async Task A_student_asks_why_an_answer_was_wrong_only_after_approval()
        {
            var setup = await SetupAsync();
            var question = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(setup.Client, "/api/questions", new SaveQuestionRequest
            {
                ChapterId = setup.Chapter.Id, Type = QuestionKind.TrueFalse, Difficulty = Difficulty.Easy, Text = "المقاومة تقل بزيادة الطول", CorrectAnswer = false,
            }));
            var exam = await TestApi.ReadAsync<ExamDto>(await TestApi.PostAsync(setup.Client, "/api/exams", new CreateExamRequest
            {
                Title = "امتحان قصير", GroupIds = [setup.Group.Id], Timing = ExamTimingKind.Window, StartsAt = Now.AddHours(-1), EndsAt = Now.AddHours(1), DurationMinutes = 10,
                Questions = [new ExamQuestionInput { QuestionId = question.Id }],
            }));
            var (_, student) = await StudentAsync(setup);
            var session = await TestApi.ReadAsync<ExamSessionDto>(await student.PostAsync($"/api/my/exams/{exam.Id}/start", null));
            await student.PutAsJsonAsync($"/api/my/exams/attempts/{session.AttemptId}/answers/{question.Id}", new SaveAnswerRequest { TrueFalse = true });
            await student.PostAsync($"/api/my/exams/attempts/{session.AttemptId}/submit", null);

            var results = await TestApi.ReadAsync<ExamResultsDto>(await setup.Client.GetAsync($"/api/exams/{exam.Id}/results"));
            var review = await TestApi.ReadAsync<AttemptReviewDto>(await setup.Client.GetAsync($"/api/exams/attempts/{results.Rows.Single().AttemptId}"));
            var answerId = review.Answers.Single().AnswerId;

            await TestApi.AssertProblemAsync(await TestApi.PostAsync(student, "/api/my/chat/threads", new StartChatRequest { Kind = "Mistake", ExamAnswerId = answerId }), HttpStatusCode.Conflict, "Chat.NotApprovedYet");
            await setup.Client.PostAsync($"/api/exams/attempts/{review.AttemptId}/approve", null);

            var thread = await TestApi.ReadAsync<ChatThreadDto>(await TestApi.PostAsync(student, "/api/my/chat/threads", new StartChatRequest { Kind = "Mistake", ExamAnswerId = answerId }));
            Assert.Equal("المقاومة تقل بزيادة الطول", thread.Title);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(student, $"/api/my/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "ليه غلط؟" })).StatusCode);

            // Another student cannot ask about this answer.
            var (_, other) = await StudentAsync(setup);
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(other, "/api/my/chat/threads", new StartChatRequest { Kind = "Mistake", ExamAnswerId = answerId }), HttpStatusCode.NotFound, "Chat.AnswerNotFound");
        }

        [Fact]
        public async Task The_teacher_has_a_helper_with_the_chapter_booklet()
        {
            var setup = await SetupAsync();
            var thread = await TestApi.ReadAsync<ChatThreadDto>(await TestApi.PostAsync(setup.Client, "/api/ai/chat/threads", new StartChatRequest { Kind = "TeacherHelper", ChapterId = setup.Chapter.Id }));
            Assert.Equal("الكهربية", thread.Title);
            var answered = await TestApi.ReadAsync<ChatThreadDto>(await TestApi.PostAsync(setup.Client, $"/api/ai/chat/threads/{thread.Id}/messages", new SendChatRequest { Text = "اقترح 3 أسئلة صعبة" }));
            Assert.Contains("ملزمة.pdf", answered.Messages[1].Text);
            Assert.Single((await TestApi.ReadAsync<ChatHomeDto>(await setup.Client.GetAsync("/api/ai/chat"))).Threads);
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(setup.Client, "/api/ai/chat/threads", new StartChatRequest { Kind = "Lesson", ChapterId = setup.Chapter.Id }), HttpStatusCode.BadRequest, "Chat.WrongKind");
        }
    }
}
