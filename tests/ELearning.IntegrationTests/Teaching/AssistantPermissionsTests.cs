using ELearning.IntegrationTests.Infrastructure;
using ELearning.Services.Tracking;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Teaching;
using ELearning.Shared.DTOs.Tracking;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ELearning.IntegrationTests.Teaching
{
    // Permissions per assistant (owner's decision D2.1): the teacher ticks what each assistant may do,
    // the API refuses the rest at once, and the board hides what the assistant may not see.
    [Collection(ApiCollection.Name)]
    public class AssistantPermissionsTests
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public AssistantPermissionsTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private static Task<HttpResponseMessage> SetPermissionsAsync(HttpClient teacher, int assistantId, params string[] permissions)
        {
            return teacher.PutAsJsonAsync($"/api/assistants/{assistantId}/permissions", new SetPermissionsRequest { Permissions = permissions.ToList() });
        }

        [Fact]
        public async Task A_new_assistant_may_do_everything_until_the_teacher_changes_it()
        {
            var teacher = await _api.CreateTeacherAsync();
            var (_, session, assistant) = await _api.CreateAssistantAsync(teacher);

            Assert.Equal(new[] { "Students", "Groups", "Attendance", "Payments", "ExtraColumns", "Codes", "Exams" }, assistant.Permissions);
            Assert.Equal(assistant.Permissions, session.ActiveMembership!.Permissions);
        }

        [Fact]
        public async Task An_attendance_only_assistant_is_refused_everything_else_at_once()
        {
            var teacher = await _api.CreateTeacherAsync();
            var teacherClient = _api.TeacherClient(teacher);
            var (_, session, assistant) = await _api.CreateAssistantAsync(teacher);
            var assistantClient = _api.WithToken(session.AccessToken);
            var group = await _api.CreateGroupAsync(teacherClient);
            var student = await _api.CreateStudentAsync(teacherClient, group.Id);
            var today = LessonCalendar.EgyptToday(_fixture.Clock);

            Assert.Equal(HttpStatusCode.NoContent, (await SetPermissionsAsync(teacherClient, assistant.Id, "Attendance")).StatusCode);

            // The same token, no new login: refused at once.
            await TestApi.AssertProblemAsync(await assistantClient.GetAsync("/api/students"), HttpStatusCode.Forbidden, "Auth.PermissionDenied");
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(assistantClient, "/api/groups", new SaveGroupRequest
            {
                Name = "Not allowed",
                GradeLevel = 1,
                Schedules = [new ScheduleDto { DayOfWeek = DayOfWeek.Monday, StartTime = new TimeOnly(10, 0), EndTime = new TimeOnly(11, 0) }],
            }), HttpStatusCode.Forbidden, "Auth.PermissionDenied");
            var pay = await assistantClient.PutAsJsonAsync("/api/board/payments",
                new SetPaymentRequest { StudentId = student.Id, Year = today.Year, Month = today.Month, IsPaid = true });
            await TestApi.AssertProblemAsync(pay, HttpStatusCode.Forbidden, "Auth.PermissionDenied");

            // Reading groups is fine (the board needs them), and the board works without the payment part.
            Assert.Equal(HttpStatusCode.OK, (await assistantClient.GetAsync("/api/groups")).StatusCode);
            await teacherClient.PutAsJsonAsync("/api/board/payments",
                new SetPaymentRequest { StudentId = student.Id, Year = today.Year, Month = today.Month, IsPaid = true });
            var boardResponse = await assistantClient.GetAsync($"/api/board?groupId={group.Id}&year={today.Year}&month={today.Month}");
            var board = JsonSerializer.Deserialize<BoardDto>(await boardResponse.Content.ReadAsStringAsync(), JsonOptions)!;
            Assert.True(board.CanMarkAttendance);
            Assert.False(board.CanSeePayments);
            Assert.False(board.Rows.Single().IsPaid);

            var unpaidFilter = await assistantClient.GetAsync($"/api/board?groupId={group.Id}&year={today.Year}&month={today.Month}&filter=Unpaid");
            await TestApi.AssertProblemAsync(unpaidFilter, HttpStatusCode.Forbidden, "Auth.PermissionDenied");

            // After the next session renewal the website knows the new permissions too.
            var renewed = await TestApi.ReadAsync<SessionDto>(await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh",
                new RefreshRequest { RefreshToken = session.RefreshToken, TenantId = teacher.Tenant.Id }));
            Assert.Equal(new[] { "Attendance" }, renewed.ActiveMembership!.Permissions);
        }

        [Fact]
        public async Task The_teacher_always_may_do_everything_and_only_the_teacher_sets_permissions()
        {
            var teacher = await _api.CreateTeacherAsync();
            var (_, session, assistant) = await _api.CreateAssistantAsync(teacher);
            var assistantClient = _api.WithToken(session.AccessToken);

            Assert.Equal(HttpStatusCode.Forbidden, (await SetPermissionsAsync(assistantClient, assistant.Id, "Students", "Groups")).StatusCode);
            Assert.Null(teacher.Session.ActiveMembership!.Permissions);
            Assert.Equal(HttpStatusCode.OK, (await _api.TeacherClient(teacher).GetAsync("/api/students")).StatusCode);
        }

        [Fact]
        public async Task Permissions_can_be_chosen_when_adding_and_unknown_names_are_ignored()
        {
            var teacher = await _api.CreateTeacherAsync();
            var phone = TestApi.NextPhone();
            var response = await TestApi.PostAsync(_api.TeacherClient(teacher), "/api/assistants", new CreateAssistantRequest
            {
                FullName = "Payments only",
                PhoneNumber = phone,
                Email = TestApi.NextEmail(),
                Username = "pay-" + phone,
                Password = TestApi.FirstPassword,
                Permissions = ["Payments", "MakeCoffee"],
            });

            var created = await TestApi.ReadAsync<CreateAssistantResponse>(response);
            Assert.Equal(new[] { "Payments" }, created.Assistant.Permissions);
        }
    }
}
