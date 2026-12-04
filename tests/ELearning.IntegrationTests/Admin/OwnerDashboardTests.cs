using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Codes;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace ELearning.IntegrationTests.Admin
{
    // The owner's dashboard (decision L10): numbers, teachers, security, and owner-only access.
    // The test run shares one hub with other tests, so numbers are compared before and after.
    [Collection(ApiCollection.Name)]
    public class OwnerDashboardTests
    {
        private readonly TestApi _api;

        public OwnerDashboardTests(ApiFixture fixture)
        {
            _api = new TestApi(fixture);
        }

        private async Task<DashboardOverviewDto> OverviewAsync()
        {
            var admin = await _api.AdminClientAsync();
            return await TestApi.ReadAsync<DashboardOverviewDto>(await admin.GetAsync("/api/admin/dashboard"));
        }

        [Fact]
        public async Task The_overview_counts_new_students_subscriptions_codes_and_expected_income()
        {
            var before = await OverviewAsync();

            var teacher = await _api.CreateTeacherAsync();
            var (_, studentClient) = await _api.NewLoggedInStudentAsync(teacher);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.RedeemAsync(studentClient, await _api.NewCodeAsync(CodeKind.Subscription30))).StatusCode);

            var after = await OverviewAsync();

            Assert.Equal(before.Teachers + 1, after.Teachers);
            Assert.Equal(before.Students + 1, after.Students);
            Assert.Equal(before.NewStudentsThisWeek + 1, after.NewStudentsThisWeek);
            Assert.Equal(before.ActiveSubscriptions + 1, after.ActiveSubscriptions);
            Assert.Equal(before.PaidCodesUsed + 1, after.PaidCodesUsed);
            Assert.Equal(50m, after.MonthlyFee);
            Assert.Equal(before.ExpectedIncome + 50m, after.ExpectedIncome);
            Assert.Equal(8, after.NewStudentsByWeek.Count);
            Assert.True(after.NewStudentsByWeek[^1].Count >= 1);
            Assert.Empty(after.UnreachableTeachers);
        }

        [Fact]
        public async Task Each_teacher_shows_students_groups_assistants_codes_and_last_login()
        {
            var teacher = await _api.CreateTeacherAsync();
            await _api.CreateAssistantAsync(teacher);
            var (_, studentClient) = await _api.NewLoggedInStudentAsync(teacher);
            await TestApi.RedeemAsync(studentClient, await _api.NewCodeAsync(CodeKind.Subscription30));

            var admin = await _api.AdminClientAsync();
            var teachers = await TestApi.ReadAsync<List<DashboardTeacherDto>>(await admin.GetAsync("/api/admin/dashboard/teachers"));
            var row = teachers.Single(t => t.TenantId == teacher.Tenant.Id);

            Assert.Equal(teacher.Login.Username, row.TeacherUsername);
            Assert.NotNull(row.TeacherLastLoginAt);
            Assert.Equal(1, row.Assistants);
            Assert.Equal(1, row.Students);
            Assert.Equal(1, row.Groups);
            Assert.Equal(1, row.ActiveSubscriptions);
            Assert.Equal(1, row.PaidCodesUsed);
            Assert.Equal(50m, row.ExpectedIncome);
        }

        [Fact]
        public async Task The_security_page_lists_device_locks_which_the_owner_can_clear()
        {
            var teacher = await _api.CreateTeacherAsync();
            var (student, _) = await _api.NewLoggedInStudentAsync(teacher);
            await _api.LoginAsync(student.PhoneNumber, TestApi.DefaultPassword, "second-phone");

            var admin = await _api.AdminClientAsync();
            var security = await TestApi.ReadAsync<DashboardSecurityDto>(await admin.GetAsync("/api/admin/dashboard/security"));
            var locked = Assert.Single(security.DeviceLocks, l => l.PhoneNumber == student.PhoneNumber);
            Assert.Contains(teacher.Tenant.DisplayName, locked.Teachers);

            var clear = await admin.PostAsync($"/api/admin/dashboard/accounts/{locked.AccountId}/clear-device", null);
            Assert.Equal(HttpStatusCode.NoContent, clear.StatusCode);

            // The student can log in again from the new phone, and the action is in the log.
            await _api.LoginStudentAsync(student.PhoneNumber, "second-phone");
            security = await TestApi.ReadAsync<DashboardSecurityDto>(await admin.GetAsync("/api/admin/dashboard/security"));
            Assert.DoesNotContain(security.DeviceLocks, l => l.PhoneNumber == student.PhoneNumber);
            Assert.Contains(security.RecentActions, a => a.Action == "DeviceCleared" && a.EntityId == locked.AccountId.ToString());
        }

        [Fact]
        public async Task The_owner_can_lift_a_wrong_password_lock()
        {
            var teacher = await _api.CreateTeacherAsync();
            for (var i = 0; i < 5; i++)
                await _api.LoginAsync(teacher.Login.Phone, "WrongPassword1");
            await TestApi.AssertProblemAsync(await _api.LoginAsync(teacher.Login.Phone, teacher.Login.Password), HttpStatusCode.Forbidden, "Auth.AccountLocked");

            var admin = await _api.AdminClientAsync();
            var security = await TestApi.ReadAsync<DashboardSecurityDto>(await admin.GetAsync("/api/admin/dashboard/security"));
            var locked = Assert.Single(security.PasswordLocks, l => l.PhoneNumber == teacher.Login.Phone);
            Assert.NotNull(locked.LockedUntil);

            Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/dashboard/accounts/{locked.AccountId}/unlock", null)).StatusCode);
            await _api.LoginStaffAsync(teacher.Login);
        }

        [Fact]
        public async Task Owner_actions_are_written_to_the_log()
        {
            var teacher = await _api.CreateTeacherAsync();
            var admin = await _api.AdminClientAsync();
            await admin.PutAsync($"/api/admin/tenants/{teacher.Tenant.Id}/status", JsonBody(new SetTenantStatusRequest { IsActive = false }));

            var actions = await _api.ReadHubAsync(hub => hub.AuditLogs
                .Where(l => l.EntityName == nameof(Tenant) && l.EntityId == teacher.Tenant.Id.ToString())
                .Select(l => l.Action)
                .ToListAsync());

            Assert.Contains("TeacherRegistered", actions);
            Assert.Contains("TeacherTurnedOff", actions);
        }

        [Fact]
        public async Task Only_the_owner_can_open_the_dashboard()
        {
            var teacher = await _api.CreateTeacherAsync();
            var teacherClient = _api.TeacherClient(teacher);

            Assert.Equal(HttpStatusCode.Forbidden, (await teacherClient.GetAsync("/api/admin/dashboard")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await teacherClient.GetAsync("/api/admin/dashboard/security")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous().GetAsync("/api/admin/dashboard/teachers")).StatusCode);
        }

        private static StringContent JsonBody(object value)
        {
            return new StringContent(System.Text.Json.JsonSerializer.Serialize(value, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)),
                System.Text.Encoding.UTF8, "application/json");
        }
    }
}
