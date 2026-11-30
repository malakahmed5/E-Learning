using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Alerts;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Teaching;
using System.Net;

namespace ELearning.IntegrationTests.Teaching
{
    // A student account works on one device (owner's decisions L6, L7, L9 of 2026-11-26):
    // a login from a second device locks the account everywhere and alerts the staff;
    // the staff clear the device, with no limit, and the next login links the new device.
    [Collection(ApiCollection.Name)]
    public class DeviceResetTests
    {
        private readonly TestApi _api;

        public DeviceResetTests(ApiFixture fixture)
        {
            _api = new TestApi(fixture);
        }

        // A teacher with one student who has a password (so the student can log in).
        private async Task<(CreatedTeacher Teacher, HttpClient TeacherClient, StudentDto Student)> TeacherWithStudentAsync()
        {
            var teacher = await _api.CreateTeacherAsync();
            var teacherClient = _api.TeacherClient(teacher);
            var group = await _api.CreateGroupAsync(teacherClient);
            var student = await _api.CreateStudentAsync(teacherClient, group.Id);
            await _api.SetPasswordAsync(student.PhoneNumber);
            return (teacher, teacherClient, student);
        }

        private static Task<HttpResponseMessage> ResetAsync(HttpClient staffClient, int studentId)
        {
            return staffClient.PostAsync($"/api/students/{studentId}/device-reset", null);
        }

        private static async Task<List<StaffAlertDto>> AlertsAsync(HttpClient staffClient)
        {
            return await TestApi.ReadAsync<List<StaffAlertDto>>(await staffClient.GetAsync("/api/alerts"));
        }

        [Fact]
        public async Task The_students_list_says_whether_a_device_is_linked()
        {
            var (_, teacherClient, student) = await TeacherWithStudentAsync();
            Assert.False((await _api.GetStudentAsync(teacherClient, student.Id)).HasDevice);

            await _api.LoginStudentAsync(student.PhoneNumber, "phone-1");
            Assert.True((await _api.GetStudentAsync(teacherClient, student.Id)).HasDevice);

            Assert.Equal(HttpStatusCode.OK, (await ResetAsync(teacherClient, student.Id)).StatusCode);
            Assert.False((await _api.GetStudentAsync(teacherClient, student.Id)).HasDevice);
        }

        [Fact]
        public async Task A_second_device_locks_the_account_on_both_devices_and_alerts_the_staff()
        {
            var (teacher, teacherClient, student) = await TeacherWithStudentAsync();
            var (_, assistantSession, _) = await _api.CreateAssistantAsync(teacher);
            var assistantClient = _api.WithToken(assistantSession.AccessToken);

            var firstPhone = await _api.LoginStudentAsync(student.PhoneNumber, "phone-1");
            var firstPhoneClient = _api.WithToken(firstPhone.AccessToken);
            Assert.Equal(HttpStatusCode.OK, (await firstPhoneClient.GetAsync("/api/profile")).StatusCode);

            // The right password from another phone: refused, and no code is sent.
            var emailsBefore = _api.Emails.SentTo(TestApi.EmailFor(student.PhoneNumber)).Count;
            var secondPhone = await _api.LoginAsync(student.PhoneNumber, TestApi.DefaultPassword, "phone-2");
            await TestApi.AssertProblemAsync(secondPhone, HttpStatusCode.Forbidden, "Auth.DeviceBlocked");
            Assert.Equal(emailsBefore, _api.Emails.SentTo(TestApi.EmailFor(student.PhoneNumber)).Count);

            // The first phone is out too: its open page stops at once, and its saved login no longer renews.
            await TestApi.AssertProblemAsync(await firstPhoneClient.GetAsync("/api/profile"), HttpStatusCode.Forbidden, "Auth.DeviceBlocked");
            var refresh = await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh",
                new RefreshRequest { RefreshToken = firstPhone.RefreshToken, DeviceId = "phone-1" });
            Assert.NotEqual(HttpStatusCode.OK, refresh.StatusCode);
            var firstPhoneAgain = await _api.LoginAsync(student.PhoneNumber, TestApi.DefaultPassword, "phone-1");
            await TestApi.AssertProblemAsync(firstPhoneAgain, HttpStatusCode.Forbidden, "Auth.DeviceBlocked");

            // The teacher and the assistant both see one alert about this student, even after more tries.
            await _api.LoginAsync(student.PhoneNumber, TestApi.DefaultPassword, "phone-3");
            var teacherAlert = Assert.Single(await AlertsAsync(teacherClient));
            Assert.Equal("TwoDeviceLogin", teacherAlert.Kind);
            Assert.Equal(student.Id, teacherAlert.StudentId);
            Assert.Equal(student.FullName, teacherAlert.StudentName);
            Assert.Single(await AlertsAsync(assistantClient));
        }

        [Fact]
        public async Task Clearing_the_device_unlocks_the_account_closes_the_alert_and_the_next_device_becomes_the_one()
        {
            var (teacher, teacherClient, student) = await TeacherWithStudentAsync();
            var (_, assistantSession, _) = await _api.CreateAssistantAsync(teacher);
            var assistantClient = _api.WithToken(assistantSession.AccessToken);

            await _api.LoginStudentAsync(student.PhoneNumber, "old-phone");
            await _api.LoginAsync(student.PhoneNumber, TestApi.DefaultPassword, "new-phone");

            var reset = await ResetAsync(assistantClient, student.Id);
            Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
            Assert.Equal(1, (await TestApi.ReadAsync<DeviceResetDto>(reset)).TotalResets);
            Assert.Empty(await AlertsAsync(teacherClient));

            // The new phone logs in and becomes the one device; the old one is now the second device.
            await _api.LoginStudentAsync(student.PhoneNumber, "new-phone");
            var oldPhone = await _api.LoginAsync(student.PhoneNumber, TestApi.DefaultPassword, "old-phone");
            await TestApi.AssertProblemAsync(oldPhone, HttpStatusCode.Forbidden, "Auth.DeviceBlocked");
        }

        [Fact]
        public async Task There_is_no_limit_on_device_changes()
        {
            var (_, teacherClient, student) = await TeacherWithStudentAsync();

            for (var phone = 1; phone <= 4; phone++)
            {
                await _api.LoginStudentAsync(student.PhoneNumber, "phone-" + phone);
                var reset = await ResetAsync(teacherClient, student.Id);
                Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
                Assert.Equal(phone, (await TestApi.ReadAsync<DeviceResetDto>(reset)).TotalResets);
            }
        }

        [Fact]
        public async Task Clearing_needs_a_linked_device()
        {
            var (_, teacherClient, student) = await TeacherWithStudentAsync();

            // The student never logged in, so there is nothing to clear.
            await TestApi.AssertProblemAsync(await ResetAsync(teacherClient, student.Id), HttpStatusCode.Conflict, "Device.NotLinked");
        }

        [Fact]
        public async Task An_alert_can_be_closed_by_hand()
        {
            var (_, teacherClient, student) = await TeacherWithStudentAsync();
            await _api.LoginStudentAsync(student.PhoneNumber, "phone-1");
            await _api.LoginAsync(student.PhoneNumber, TestApi.DefaultPassword, "phone-2");
            var alert = Assert.Single(await AlertsAsync(teacherClient));

            var resolve = await teacherClient.PostAsync($"/api/alerts/{alert.Id}/resolve", null);

            Assert.Equal(HttpStatusCode.NoContent, resolve.StatusCode);
            Assert.Empty(await AlertsAsync(teacherClient));
        }

        [Fact]
        public async Task Students_cannot_read_the_alerts()
        {
            var (_, _, student) = await TeacherWithStudentAsync();
            var session = await _api.LoginStudentAsync(student.PhoneNumber, "phone-1");

            Assert.Equal(HttpStatusCode.Forbidden, (await _api.WithToken(session.AccessToken).GetAsync("/api/alerts")).StatusCode);
        }

        [Fact]
        public async Task An_assistant_clearing_a_device_is_in_the_activity_log()
        {
            var (teacher, teacherClient, student) = await TeacherWithStudentAsync();
            var (_, session, assistant) = await _api.CreateAssistantAsync(teacher);
            await _api.LoginStudentAsync(student.PhoneNumber, "phone-1");

            var reset = await ResetAsync(_api.WithToken(session.AccessToken), student.Id);
            Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

            var logResponse = await teacherClient.GetAsync("/api/audit-logs?pageSize=100");
            var log = (await TestApi.ReadAsync<PaginatedResult<AuditLogDto>>(logResponse)).Data;
            var row = Assert.Single(log, entry => entry.Action == "DeviceReset");
            Assert.Equal(assistant.Id, row.UserId);
            Assert.Equal("Student", row.EntityName);
            Assert.Equal(student.Id.ToString(), row.EntityId);
        }

        [Fact]
        public async Task The_lock_counts_at_every_teacher_of_the_student()
        {
            var (_, firstTeacherClient, student) = await TeacherWithStudentAsync();

            // The same person also studies with a second teacher. They have ONE account and ONE device.
            var secondTeacher = await _api.CreateTeacherAsync();
            var secondTeacherClient = _api.TeacherClient(secondTeacher);
            var secondGroup = await _api.CreateGroupAsync(secondTeacherClient);
            await _api.CreateStudentAsync(secondTeacherClient, secondGroup.Id, student.PhoneNumber);

            await _api.LoginStudentAsync(student.PhoneNumber, "phone-1");
            await _api.LoginAsync(student.PhoneNumber, TestApi.DefaultPassword, "phone-2");

            // Both teachers' staff are alerted.
            Assert.Single(await AlertsAsync(firstTeacherClient));
            Assert.Single(await AlertsAsync(secondTeacherClient));
        }
    }
}
