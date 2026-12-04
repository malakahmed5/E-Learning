using ELearning.API.Messaging;
using ELearning.Infrastructure.Data.DbContexts;
using ELearning.IntegrationTests.Infrastructure;
using ELearning.Services.Messaging;
using ELearning.Services.Tracking;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Codes;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.DTOs.Messaging;
using ELearning.Shared.DTOs.Teaching;
using ELearning.Shared.DTOs.Tracking;
using ELearningHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ELearning.IntegrationTests.Messaging
{
    // Module 8 (docs/15): WhatsApp messages to parents, with the fake sender.
    [Collection(ApiCollection.Name)]
    public class WhatsAppTests
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public WhatsAppTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateTime Now => _fixture.Clock.GetUtcNow().UtcDateTime;
        private DateOnly Today => LessonCalendar.EgyptToday(_fixture.Clock);
        private FakeWhatsAppSender Outbox => _fixture.Services.GetRequiredService<FakeWhatsAppSender>();

        private sealed record Setup(CreatedTeacher Teacher, HttpClient Client, GroupDto Group);

        private async Task<Setup> SetupAsync(int messages = 100, string? number = "01012345678")
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await TestApi.ReadAsync<GroupDto>(await TestApi.PostAsync(client, "/api/groups", new SaveGroupRequest
            {
                Name = "واتساب " + Guid.NewGuid().ToString("N")[..4],
                GradeLevel = 1,
                Schedules = Enum.GetValues<DayOfWeek>().Select(day => new ScheduleDto { DayOfWeek = day, StartTime = new TimeOnly(16, 0), EndTime = new TimeOnly(18, 0) }).ToList(),
            }));
            if (messages > 0)
            {
                var owner = await _api.AdminClientAsync();
                var plan = await TestApi.ReadAsync<MessagePlanDto>(await TestApi.PostAsync(owner, "/api/admin/whatsapp/plans", new SaveMessagePlanRequest
                {
                    Name = "رسايل " + Guid.NewGuid().ToString("N")[..6], Price = 50, MessagesPerMonth = messages,
                }));
                Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(owner, $"/api/admin/whatsapp/teachers/{teacher.Tenant.Id}/activate", new ActivateMessagePlanRequest { PlanId = plan.Id })).StatusCode);
            }
            if (number is not null)
                Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/whatsapp/settings", new WhatsAppSettingsDto { Number = number })).StatusCode);
            return new Setup(teacher, client, group);
        }

        private async Task<StudentDto> StudentAsync(Setup setup, string name, bool consent = true, string parentNumber = "01155501234")
        {
            var request = TestApi.NewStudentRequest(setup.Group.Id, fullName: name);
            request.ParentConsent = consent;
            request.ParentWhatsApp = parentNumber;
            var response = await TestApi.PostAsync(setup.Client, "/api/students", request);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            return await TestApi.ReadAsync<StudentDto>(response);
        }

        private async Task<List<ParentMessageDto>> MessagesAsync(HttpClient client, string? kind = null)
        {
            var page = await TestApi.ReadAsync<PaginatedResult<ParentMessageDto>>(await client.GetAsync("/api/whatsapp/messages" + (kind is null ? "" : "?kind=" + kind)));
            return page.Data.ToList();
        }

        private async Task CloseLessonAsync(Setup setup)
        {
            var response = await TestApi.PostAsync(setup.Client, "/api/board/attendance/close-lesson", new CloseLessonRequest { GroupId = setup.Group.Id, Date = Today });
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Closing_a_lesson_messages_the_parents_of_absent_students_once_and_only_with_consent()
        {
            var setup = await SetupAsync();
            var present = await StudentAsync(setup, "Present Student");
            await StudentAsync(setup, "Absent Student", parentNumber: "01155507777");
            await StudentAsync(setup, "No Consent", consent: false);
            await setup.Client.PutAsJsonAsync("/api/board/attendance", new SetAttendanceRequest { StudentId = present.Id, Date = Today, Status = AttendanceMark.Present }, JsonOptions);

            await CloseLessonAsync(setup);
            var message = Assert.Single(await MessagesAsync(setup.Client));
            Assert.Equal(("Absent Student", "Absence", "Sent", "01155507777"), (message.StudentName, message.Kind, message.Status, message.ToNumber));
            Assert.Contains("غاب", message.Text);
            Assert.Contains(Outbox.Outbox, m => m.From == "01012345678" && m.To == "01155507777" && m.Text == message.Text);

            // Closing again sends nothing new.
            await CloseLessonAsync(setup);
            Assert.Single(await MessagesAsync(setup.Client));
            var status = await TestApi.ReadAsync<WhatsAppStatusDto>(await setup.Client.GetAsync("/api/whatsapp"));
            Assert.Equal(1, status.Current!.MessagesUsed);
            Assert.Equal(1, status.SentThisMonth);
        }

        [Fact]
        public async Task Without_a_package_or_a_number_messages_are_kept_as_not_sent_and_a_kind_can_be_turned_off()
        {
            var noPackage = await SetupAsync(messages: 0);
            await StudentAsync(noPackage, "Waiting Student");
            await CloseLessonAsync(noPackage);
            Assert.Equal("NoPackage", Assert.Single(await MessagesAsync(noPackage.Client)).Status);
            Assert.Equal(1, (await TestApi.ReadAsync<WhatsAppStatusDto>(await noPackage.Client.GetAsync("/api/whatsapp"))).NotSentThisMonth);

            var noNumber = await SetupAsync(number: null);
            await StudentAsync(noNumber, "Waiting Student");
            await CloseLessonAsync(noNumber);
            Assert.Equal("NoNumber", Assert.Single(await MessagesAsync(noNumber.Client)).Status);

            var off = await SetupAsync();
            await off.Client.PutAsJsonAsync("/api/whatsapp/settings", new WhatsAppSettingsDto { Number = "01012345678", SendAbsence = false });
            await StudentAsync(off, "Quiet Student");
            await CloseLessonAsync(off);
            Assert.Empty(await MessagesAsync(off.Client));
        }

        [Fact]
        public async Task A_used_up_package_stops_sending_and_a_failed_send_gives_the_message_back()
        {
            var setup = await SetupAsync(messages: 2);
            await StudentAsync(setup, "First", parentNumber: "01155500000");   // the fake sender refuses numbers ending in 0000
            await StudentAsync(setup, "Second", parentNumber: "01155501111");
            await StudentAsync(setup, "Third", parentNumber: "01155502222");
            await StudentAsync(setup, "Fourth", parentNumber: "01155503333");
            await CloseLessonAsync(setup);

            var messages = await MessagesAsync(setup.Client);
            Assert.Equal(4, messages.Count);
            Assert.Equal("Failed", messages.Single(m => m.StudentName == "First").Status);
            Assert.Equal(2, messages.Count(m => m.Status == "Sent"));
            Assert.Equal("NoPackage", Assert.Single(messages, m => m.Status == "NoPackage").Status);
            Assert.Equal(2, (await TestApi.ReadAsync<WhatsAppStatusDto>(await setup.Client.GetAsync("/api/whatsapp"))).Current!.MessagesUsed);
        }

        [Fact]
        public async Task An_approved_exam_sends_the_grade_to_the_parent()
        {
            var setup = await SetupAsync();
            var chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(setup.Client, "/api/chapters", new CreateChapterRequest { Name = "رسايل", GradeLevel = 1 }));
            var question = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(setup.Client, "/api/questions", new SaveQuestionRequest
            {
                ChapterId = chapter.Id, Type = QuestionKind.TrueFalse, Difficulty = Difficulty.Easy, Text = "عبارة للرسايل", CorrectAnswer = true, Points = 4,
            }));
            var exam = await TestApi.ReadAsync<ExamDto>(await TestApi.PostAsync(setup.Client, "/api/exams", new CreateExamRequest
            {
                Title = "امتحان الشهر", GroupIds = [setup.Group.Id], Timing = ExamTimingKind.Window, StartsAt = Now.AddMinutes(-10), EndsAt = Now.AddHours(1), DurationMinutes = 10,
                Questions = [new ExamQuestionInput { QuestionId = question.Id }],
            }));

            var student = await StudentAsync(setup, "Exam Student");
            await _api.SetPasswordAsync(student.PhoneNumber);
            var login = await _api.LoginStudentAsync(student.PhoneNumber, "phone-" + student.Id);
            if (login.ActiveMembership is null)
                login = await TestApi.ReadAsync<SessionDto>(await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh", new RefreshRequest { RefreshToken = login.RefreshToken, DeviceId = "phone-" + student.Id, TenantId = setup.Teacher.Tenant.Id }));
            var client = _api.WithToken(login.AccessToken);
            await TestApi.RedeemAsync(client, await _api.NewCodeAsync(CodeKind.FreeWeek));
            var session = await TestApi.ReadAsync<ExamSessionDto>(await client.PostAsync($"/api/my/exams/{exam.Id}/start", null));
            await client.PutAsJsonAsync($"/api/my/exams/attempts/{session.AttemptId}/answers/{question.Id}", new SaveAnswerRequest { TrueFalse = true });
            await client.PostAsync($"/api/my/exams/attempts/{session.AttemptId}/submit", null);

            Assert.Empty(await MessagesAsync(setup.Client, "ExamGrade"));
            await setup.Client.PostAsync($"/api/exams/attempts/{session.AttemptId}/approve", null);
            var message = Assert.Single(await MessagesAsync(setup.Client, "ExamGrade"));
            Assert.Contains("«امتحان الشهر» هي 4 من 4", message.Text);
        }

        [Fact]
        public async Task The_job_sends_missed_homework_after_the_deadline_and_the_monthly_report_on_the_teachers_month_end()
        {
            var setup = await SetupAsync();
            var chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(setup.Client, "/api/chapters", new CreateChapterRequest { Name = "واجب", GradeLevel = 1 }));
            var question = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(setup.Client, "/api/questions", new SaveQuestionRequest
            {
                ChapterId = chapter.Id, Type = QuestionKind.TrueFalse, Difficulty = Difficulty.Easy, Text = "عبارة الواجب", CorrectAnswer = true,
            }));
            var student = await StudentAsync(setup, "Homework Student");
            // Only activated students are expected to hand in homework.
            await _api.SetPasswordAsync(student.PhoneNumber);
            var login = await _api.LoginStudentAsync(student.PhoneNumber, "phone-" + student.Id);
            if (login.ActiveMembership is null)
                login = await TestApi.ReadAsync<SessionDto>(await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh", new RefreshRequest { RefreshToken = login.RefreshToken, DeviceId = "phone-" + student.Id, TenantId = setup.Teacher.Tenant.Id }));
            await TestApi.RedeemAsync(_api.WithToken(login.AccessToken), await _api.NewCodeAsync(CodeKind.FreeWeek));
            var created = await TestApi.PostAsync(setup.Client, "/api/homework", new CreateHomeworkRequest { Title = "واجب الكهربية", LessonDate = Today, GroupIds = [setup.Group.Id], QuestionIds = [question.Id] });
            Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());

            // Before the deadline: nothing.
            await ParentMessagesJob.RunOnceAsync(_fixture.Services.GetRequiredService<IServiceScopeFactory>());
            Assert.Empty(await MessagesAsync(setup.Client, "MissedHomework"));

            _fixture.Clock.Offset = TimeSpan.FromDays(2);
            try
            {
                await ParentMessagesJob.RunOnceAsync(_fixture.Services.GetRequiredService<IServiceScopeFactory>());
                await ParentMessagesJob.RunOnceAsync(_fixture.Services.GetRequiredService<IServiceScopeFactory>());
            }
            finally
            {
                _fixture.Clock.Offset = TimeSpan.Zero;
            }
            var missed = Assert.Single(await MessagesAsync(setup.Client, "MissedHomework"));
            Assert.Contains("واجب الكهربية", missed.Text);

            // The monthly report, for the period that ends today.
            var connection = await _api.ReadHubAsync(hub => hub.Tenants.Where(t => t.Id == setup.Teacher.Tenant.Id).Select(t => t.ConnectionString).FirstAsync());
            using (var scope = _fixture.Services.CreateScope())
            {
                await using var database = TenantDbContextFactory.Create(connection);
                var messenger = scope.ServiceProvider.GetRequiredService<ParentMessenger>();
                await messenger.ReportsAsync(database, scope.ServiceProvider.GetRequiredService<HubDbContext>(), setup.Teacher.Tenant.Id, "Mr Test", Today.AddDays(-30), Today);
                await messenger.ReportsAsync(database, scope.ServiceProvider.GetRequiredService<HubDbContext>(), setup.Teacher.Tenant.Id, "Mr Test", Today.AddDays(-30), Today);
            }
            var report = Assert.Single(await MessagesAsync(setup.Client, "MonthlyReport"));
            Assert.Contains("تقرير الطالب Homework Student", report.Text);
            Assert.Contains("الواجبات: سلّم 0 من 1", report.Text);
        }

        [Fact]
        public async Task Only_the_teacher_sees_the_whatsapp_page_and_only_the_owner_manages_packages()
        {
            var setup = await SetupAsync();
            var (_, session, _) = await _api.CreateAssistantAsync(setup.Teacher);
            var assistant = _api.WithToken(session.AccessToken);
            Assert.Equal(HttpStatusCode.Forbidden, (await assistant.GetAsync("/api/whatsapp")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await setup.Client.GetAsync("/api/admin/whatsapp/plans")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await setup.Client.PutAsJsonAsync("/api/whatsapp/settings", new WhatsAppSettingsDto { Number = "12345" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await setup.Client.PutAsJsonAsync("/api/whatsapp/settings", new WhatsAppSettingsDto { Number = "01012345678", ReportDay = 31 })).StatusCode);
        }
    }
}
