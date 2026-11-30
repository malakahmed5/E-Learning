using ELearning.Core.Contracts;
using ELearning.Core.Entities.Identity;
using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace ELearning.IntegrationTests.Admin
{
    // The owner registers teachers with a username and a first password; the teacher must change it at the first login.
    [Collection(ApiCollection.Name)]
    public class TeacherRegistrationTests
    {
        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public TeacherRegistrationTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private static CreateTenantRequest NewTeacherRequest(string? slug = null, string? phone = null)
        {
            slug ??= TestApi.NextSlug();
            return new CreateTenantRequest
            {
                Slug = slug,
                DisplayName = "Teacher " + slug,
                TeacherFullName = "Mr " + slug,
                TeacherPhoneNumber = phone ?? TestApi.NextPhone(),
                TeacherEmail = TestApi.NextEmail(),
                TeacherUsername = slug.Length >= 3 && slug.All(c => char.IsAsciiLetterLower(c) || char.IsDigit(c) || c == '-') ? slug : TestApi.NextSlug(),
                TeacherPassword = TestApi.FirstPassword,
            };
        }

        [Fact]
        public async Task Registering_a_teacher_creates_a_database_with_the_teacher_inside()
        {
            var admin = await _api.AdminClientAsync();
            var request = NewTeacherRequest();

            var response = await TestApi.PostAsync(admin, "/api/admin/tenants", request);
            var created = await TestApi.ReadAsync<CreateTenantResponse>(response);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(created.Tenant.IsActive);
            Assert.False(created.ExistingAccount);
            Assert.Equal(request.TeacherUsername, created.Tenant.TeacherUsername);

            // Open the new teacher database directly and look inside.
            var connectionString = await _api.ReadHubAsync(hub =>
                hub.Tenants.Where(t => t.Id == created.Tenant.Id).Select(t => t.ConnectionString).SingleAsync());
            var tenantDatabases = _fixture.Services.GetRequiredService<ITenantDatabaseManager>();
            await using var teacherDatabase = tenantDatabases.Open(connectionString);

            var users = await teacherDatabase.Users.ToListAsync();
            var onlyUser = Assert.Single(users);
            Assert.Equal(UserRole.Teacher, onlyUser.Role);
            Assert.Equal(request.TeacherPhoneNumber, onlyUser.PhoneNumber);
        }

        [Fact]
        public async Task Full_journey_the_teacher_logs_in_with_the_username_and_must_choose_a_password_first()
        {
            var admin = await _api.AdminClientAsync();
            var request = NewTeacherRequest();
            await TestApi.PostAsync(admin, "/api/admin/tenants", request);

            // Username, phone or email all work as the login name, and the code comes by email.
            var session = await _api.LoginStaffAsync(new StaffLogin(request.TeacherUsername, TestApi.FirstPassword, request.TeacherEmail));
            Assert.True(session.Account.MustChangePassword);
            Assert.Equal("Teacher", session.ActiveMembership!.Role);
            var client = _api.WithToken(session.AccessToken);

            // Nothing works until the teacher chooses their own password (only the profile and the change itself).
            await TestApi.AssertProblemAsync(await client.GetAsync("/api/students"), HttpStatusCode.Forbidden, "Auth.PasswordChangeRequired");
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/profile")).StatusCode);

            // The password the owner chose cannot be kept, and the current password must be right.
            var same = await client.PutAsJsonAsync("/api/account/password",
                new ChangePasswordRequest { CurrentPassword = TestApi.FirstPassword, NewPassword = TestApi.FirstPassword });
            await TestApi.AssertProblemAsync(same, HttpStatusCode.BadRequest, "Auth.SamePassword");
            var wrongCurrent = await client.PutAsJsonAsync("/api/account/password",
                new ChangePasswordRequest { CurrentPassword = "NotIt12345", NewPassword = TestApi.DefaultPassword });
            await TestApi.AssertProblemAsync(wrongCurrent, HttpStatusCode.Unauthorized, "Auth.WrongCurrentPassword");

            var change = await client.PutAsJsonAsync("/api/account/password",
                new ChangePasswordRequest { CurrentPassword = TestApi.FirstPassword, NewPassword = TestApi.DefaultPassword });
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

            // The same session now works, and the new password works with the phone and with the email.
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/students")).StatusCode);
            var byPhone = await _api.LoginStaffAsync(new StaffLogin(request.TeacherPhoneNumber, TestApi.DefaultPassword, request.TeacherEmail));
            Assert.False(byPhone.Account.MustChangePassword);
            await _api.LoginStaffAsync(new StaffLogin(request.TeacherEmail.ToUpperInvariant(), TestApi.DefaultPassword, request.TeacherEmail));
            Assert.Equal(HttpStatusCode.Unauthorized, (await _api.LoginAsync(request.TeacherUsername, TestApi.FirstPassword)).StatusCode);
        }

        [Fact]
        public async Task Usernames_and_emails_belong_to_one_account_only()
        {
            var admin = await _api.AdminClientAsync();
            var first = NewTeacherRequest();
            await TestApi.PostAsync(admin, "/api/admin/tenants", first);

            var sameUsername = NewTeacherRequest();
            sameUsername.TeacherUsername = first.TeacherUsername.ToUpperInvariant();
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(admin, "/api/admin/tenants", sameUsername), HttpStatusCode.Conflict, "User.UsernameTaken");

            var sameEmail = NewTeacherRequest();
            sameEmail.TeacherEmail = first.TeacherEmail;
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(admin, "/api/admin/tenants", sameEmail), HttpStatusCode.Conflict, "User.EmailTaken");

            // A refused registration leaves no teacher behind.
            var tenants = await TestApi.ReadAsync<List<TenantDto>>(await admin.GetAsync("/api/admin/tenants"));
            Assert.DoesNotContain(tenants, t => t.Slug == sameUsername.Slug || t.Slug == sameEmail.Slug);
        }

        [Theory]
        [InlineData("ab")]              // too short
        [InlineData("has space")]
        [InlineData("arabic-اسم")]
        public async Task Invalid_usernames_are_refused(string badUsername)
        {
            var admin = await _api.AdminClientAsync();
            var request = NewTeacherRequest();
            request.TeacherUsername = badUsername;

            var response = await TestApi.PostAsync(admin, "/api/admin/tenants", request);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Theory]
        [InlineData("short1")]          // 6 characters: caught by the request rule (minimum 8)
        [InlineData("onlyletters")]     // no digit
        [InlineData("1234567890")]      // no letter
        public async Task A_weak_first_password_is_refused(string weakPassword)
        {
            var admin = await _api.AdminClientAsync();
            var request = NewTeacherRequest();
            request.TeacherPassword = weakPassword;

            var response = await TestApi.PostAsync(admin, "/api/admin/tenants", request);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task A_teacher_of_a_second_subject_keeps_their_own_login()
        {
            var teacher = await _api.CreateTeacherAsync();
            var admin = await _api.AdminClientAsync();
            var second = NewTeacherRequest(phone: teacher.Login.Phone);

            var created = await TestApi.ReadAsync<CreateTenantResponse>(await TestApi.PostAsync(admin, "/api/admin/tenants", second));

            Assert.True(created.ExistingAccount);
            Assert.Equal(teacher.Login.Username, created.Tenant.TeacherUsername);
            var session = await _api.LoginStaffAsync(teacher.Login);
            Assert.False(session.Account.MustChangePassword);
            Assert.Equal(2, session.Memberships.Count);
        }

        [Fact]
        public async Task Two_teachers_cannot_have_the_same_link_name()
        {
            var admin = await _api.AdminClientAsync();
            var slug = TestApi.NextSlug();
            await TestApi.PostAsync(admin, "/api/admin/tenants", NewTeacherRequest(slug));

            var duplicate = await TestApi.PostAsync(admin, "/api/admin/tenants", NewTeacherRequest(slug));

            await TestApi.AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "Tenant.SlugTaken");
        }

        [Theory]
        [InlineData("admin")]                 // reserved for the platform
        [InlineData("Has-Capitals")]
        [InlineData("has spaces")]
        [InlineData("ab")]                    // too short
        [InlineData("bad'; drop database--")]
        [InlineData("../etc")]
        public async Task Invalid_link_names_are_refused(string badSlug)
        {
            var admin = await _api.AdminClientAsync();

            var response = await TestApi.PostAsync(admin, "/api/admin/tenants", NewTeacherRequest(badSlug));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Invalid_teacher_phone_is_refused()
        {
            var admin = await _api.AdminClientAsync();

            var response = await TestApi.PostAsync(admin, "/api/admin/tenants", NewTeacherRequest(phone: "12345"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task The_owner_sets_a_new_first_password_which_ends_old_sessions_and_must_be_changed()
        {
            var teacher = await _api.CreateTeacherAsync();
            var oldSession = await _api.LoginStaffAsync(teacher.Login);
            var admin = await _api.AdminClientAsync();

            var reset = await admin.PutAsJsonAsync($"/api/admin/tenants/{teacher.Tenant.Id}/teacher-password",
                new ResetPasswordRequest { NewPassword = "OwnerChose99" });
            Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

            // The old password no longer works; the new one does, and must be changed.
            Assert.Equal(HttpStatusCode.Unauthorized, (await _api.LoginAsync(teacher.Login.Phone, teacher.Login.Password)).StatusCode);
            var session = await _api.LoginStaffAsync(teacher.Login with { Password = "OwnerChose99" });
            Assert.True(session.Account.MustChangePassword);

            // Sessions opened with the old password are closed.
            var oldRefresh = await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh",
                new RefreshRequest { RefreshToken = oldSession.RefreshToken });
            Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);
        }

        [Fact]
        public async Task The_owner_adds_assistants_to_a_teacher_and_can_reset_their_password()
        {
            var teacher = await _api.CreateTeacherAsync();
            var admin = await _api.AdminClientAsync();
            var phone = TestApi.NextPhone();
            var email = TestApi.NextEmail();

            for (var i = 1; i <= 2; i++)
            {
                var assistantPhone = i == 1 ? phone : TestApi.NextPhone();
                var create = await TestApi.PostAsync(admin, $"/api/admin/tenants/{teacher.Tenant.Id}/assistants", new ELearning.Shared.DTOs.Teaching.CreateAssistantRequest
                {
                    FullName = "Owner assistant " + i,
                    PhoneNumber = assistantPhone,
                    Email = i == 1 ? email : TestApi.NextEmail(),
                    Username = "owner-assistant-" + assistantPhone,
                    Password = TestApi.FirstPassword,
                });
                Assert.Equal(HttpStatusCode.OK, create.StatusCode);
            }

            var assistants = await TestApi.ReadAsync<List<ELearning.Shared.DTOs.Teaching.AssistantDto>>(
                await admin.GetAsync($"/api/admin/tenants/{teacher.Tenant.Id}/assistants"));
            Assert.Equal(2, assistants.Count);

            // The teacher sees the same assistants, and the assistant can log in to this teacher's platform.
            var teacherView = await TestApi.ReadAsync<List<ELearning.Shared.DTOs.Teaching.AssistantDto>>(
                await _api.TeacherClient(teacher).GetAsync("/api/assistants"));
            Assert.Equal(2, teacherView.Count);
            var assistantSession = await _api.FirstLoginAndChangePasswordAsync(new StaffLogin("owner-assistant-" + phone, TestApi.FirstPassword, email));
            Assert.Equal(teacher.Tenant.Id, assistantSession.ActiveMembership!.TenantId);

            var first = assistants.Single(a => a.PhoneNumber == phone);
            var reset = await admin.PutAsJsonAsync($"/api/admin/tenants/{teacher.Tenant.Id}/assistants/{first.Id}/password",
                new ResetPasswordRequest { NewPassword = "OwnerChose99" });
            Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
            var afterReset = await _api.LoginStaffAsync(new StaffLogin(phone, "OwnerChose99", email));
            Assert.True(afterReset.Account.MustChangePassword);
        }

        [Fact]
        public async Task Teacher_public_page_shows_name_without_login_and_hides_unknown_or_inactive_teachers()
        {
            var teacher = await _api.CreateTeacherAsync("Mr Public");

            var found = await _api.Anonymous().GetAsync($"/api/auth/tenants/{teacher.Tenant.Slug}");
            var branding = await TestApi.ReadAsync<TenantBrandingDto>(found);
            Assert.Equal("Mr Public", branding.DisplayName);

            var unknown = await _api.Anonymous().GetAsync("/api/auth/tenants/nobody-here");
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

            var admin = await _api.AdminClientAsync();
            await admin.PutAsJsonAsync($"/api/admin/tenants/{teacher.Tenant.Id}/status", new { isActive = false });
            var inactive = await _api.Anonymous().GetAsync($"/api/auth/tenants/{teacher.Tenant.Slug}");
            Assert.Equal(HttpStatusCode.NotFound, inactive.StatusCode);
        }

        [Fact]
        public async Task Changing_status_of_an_unknown_teacher_gives_not_found()
        {
            var admin = await _api.AdminClientAsync();

            var response = await admin.PutAsJsonAsync("/api/admin/tenants/999999/status", new { isActive = false });

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }
}
