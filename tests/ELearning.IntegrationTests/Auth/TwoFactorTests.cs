using ELearning.IntegrationTests.Infrastructure;
using ELearning.Services.Security;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Teaching;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;

namespace ELearning.IntegrationTests.Auth
{
    // Two-factor login for everyone (owner, teacher, assistant, student): a 6-digit code sent by email at every login.
    [Collection(ApiCollection.Name)]
    public class TwoFactorTests
    {
        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public TwoFactorTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private async Task<LoginResponse> PasswordStepAsync(StaffLogin staff)
        {
            var response = await _api.LoginAsync(staff.Phone, staff.Password);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await TestApi.ReadAsync<LoginResponse>(response);
        }

        [Fact]
        public async Task Platform_admin_gets_a_session_only_after_the_emailed_code()
        {
            var session = await _api.AdminSessionAsync();

            Assert.True(session.Account.IsPlatformAdmin);
            Assert.Null(session.ActiveMembership);

            var adminList = await _api.WithToken(session.AccessToken).GetAsync("/api/admin/tenants");
            Assert.Equal(HttpStatusCode.OK, adminList.StatusCode);
        }

        [Fact]
        public async Task Password_alone_does_not_give_a_session_and_the_code_goes_to_the_email()
        {
            var teacher = await _api.CreateTeacherAsync();
            var emailsBefore = _api.Emails.SentTo(teacher.Login.Email).Count;

            var login = await PasswordStepAsync(teacher.Login);

            Assert.Equal(LoginStatus.TwoFactorRequired, login.Status);
            Assert.Null(login.Session);
            Assert.False(string.IsNullOrEmpty(login.ChallengeToken));
            Assert.Equal(Services.Email.Mailer.MaskEmail(teacher.Login.Email), login.CodeSentTo);
            Assert.Equal(emailsBefore + 1, _api.Emails.SentTo(teacher.Login.Email).Count);
            Assert.Matches(@"^\d{6}$", _api.Emails.LatestLoginCode(teacher.Login.Email));
        }

        [Fact]
        public async Task Teacher_logs_in_with_password_and_emailed_code_and_lands_at_own_platform()
        {
            var teacher = await _api.CreateTeacherAsync();

            var session = await _api.LoginStaffAsync(teacher.Login);

            Assert.NotNull(session.ActiveMembership);
            Assert.Equal(teacher.Tenant.Id, session.ActiveMembership!.TenantId);
            Assert.Equal("Teacher", session.ActiveMembership.Role);
        }

        [Fact]
        public async Task Students_also_log_in_with_a_code_from_their_email()
        {
            var teacher = await _api.CreateTeacherAsync();
            var studentPhone = await _api.AddMemberAsync(teacher.Tenant.Id, MembershipRole.Student);

            var response = await _api.LoginAsync(studentPhone, TestApi.DefaultPassword, deviceId: "phone-1");
            var login = await TestApi.ReadAsync<LoginResponse>(response);

            Assert.Equal(LoginStatus.TwoFactorRequired, login.Status);
            Assert.Null(login.Session);
            Assert.Single(_api.Emails.SentTo(TestApi.EmailFor(studentPhone)));

            var session = await _api.LoginStudentAsync(studentPhone, "phone-1");
            Assert.Equal("Student", session.ActiveMembership!.Role);
        }

        [Fact]
        public async Task A_student_must_send_the_same_device_with_the_code()
        {
            var teacher = await _api.CreateTeacherAsync();
            var studentPhone = await _api.AddMemberAsync(teacher.Tenant.Id, MembershipRole.Student);

            var login = await TestApi.ReadAsync<LoginResponse>(await _api.LoginAsync(studentPhone, TestApi.DefaultPassword, "phone-1"));
            var withoutDevice = await _api.VerifyTwoFactorAsync(login.ChallengeToken!, _api.Emails.LatestLoginCode(TestApi.EmailFor(studentPhone)));

            await TestApi.AssertProblemAsync(withoutDevice, HttpStatusCode.BadRequest, "Auth.DeviceRequired");
        }

        [Fact]
        public async Task Wrong_code_is_rejected()
        {
            var teacher = await _api.CreateTeacherAsync();
            var login = await PasswordStepAsync(teacher.Login);

            var realCode = _api.Emails.LatestLoginCode(teacher.Login.Email);
            var wrongCode = realCode[..5] + (char)('0' + (realCode[5] - '0' + 1) % 10);
            var response = await _api.VerifyTwoFactorAsync(login.ChallengeToken!, wrongCode);

            await TestApi.AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Auth.InvalidTwoFactorCode");
        }

        [Fact]
        public async Task The_same_code_cannot_be_used_twice()
        {
            var teacher = await _api.CreateTeacherAsync();

            var firstLogin = await PasswordStepAsync(teacher.Login);
            var code = _api.Emails.LatestLoginCode(teacher.Login.Email);
            Assert.Equal(HttpStatusCode.OK, (await _api.VerifyTwoFactorAsync(firstLogin.ChallengeToken!, code)).StatusCode);

            // The same challenge and code again (someone saw the email over the shoulder).
            var secondUse = await _api.VerifyTwoFactorAsync(firstLogin.ChallengeToken!, code);

            await TestApi.AssertProblemAsync(secondUse, HttpStatusCode.Unauthorized, "Auth.InvalidTwoFactorCode");
        }

        [Fact]
        public async Task A_new_login_makes_the_older_code_stop_working()
        {
            var teacher = await _api.CreateTeacherAsync();
            await PasswordStepAsync(teacher.Login);
            var oldCode = _api.Emails.LatestLoginCode(teacher.Login.Email);

            var secondLogin = await PasswordStepAsync(teacher.Login);
            var newCode = _api.Emails.LatestLoginCode(teacher.Login.Email);
            if (newCode == oldCode)
                return; // one chance in a million

            var withOld = await _api.VerifyTwoFactorAsync(secondLogin.ChallengeToken!, oldCode);
            await TestApi.AssertProblemAsync(withOld, HttpStatusCode.Unauthorized, "Auth.InvalidTwoFactorCode");
        }

        [Fact]
        public async Task Guessing_codes_locks_the_account_even_when_the_password_is_known()
        {
            var teacher = await _api.CreateTeacherAsync();

            // The attacker knows the password and logs in again before every guess.
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                var login = await PasswordStepAsync(teacher.Login);
                await _api.VerifyTwoFactorAsync(login.ChallengeToken!, "000000");
            }

            var afterGuesses = await _api.LoginAsync(teacher.Login.Phone, teacher.Login.Password);

            await TestApi.AssertProblemAsync(afterGuesses, HttpStatusCode.Forbidden, "Auth.AccountLocked");
        }

        [Fact]
        public async Task A_code_can_be_resent_but_not_more_than_once_a_minute()
        {
            var teacher = await _api.CreateTeacherAsync();
            var login = await PasswordStepAsync(teacher.Login);

            var tooSoon = await TestApi.PostAsync(_api.Anonymous(), "/api/auth/two-factor/resend",
                new ResendLoginCodeRequest { ChallengeToken = login.ChallengeToken! });
            await TestApi.AssertProblemAsync(tooSoon, HttpStatusCode.Conflict, "Auth.CodeSentTooRecently");

            try
            {
                _fixture.Clock.Offset = TimeSpan.FromSeconds(61);
                var resend = await TestApi.PostAsync(_api.Anonymous(), "/api/auth/two-factor/resend",
                    new ResendLoginCodeRequest { ChallengeToken = login.ChallengeToken! });
                Assert.Equal(HttpStatusCode.OK, resend.StatusCode);

                var verify = await _api.VerifyTwoFactorAsync(login.ChallengeToken!, _api.Emails.LatestLoginCode(teacher.Login.Email));
                Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
            }
            finally
            {
                _fixture.Clock.Offset = TimeSpan.Zero;
            }
        }

        [Fact]
        public async Task Staff_without_an_email_are_told_to_ask_for_one()
        {
            var teacher = await _api.CreateTeacherAsync();
            var assistantPhone = await _api.AddMemberAsync(teacher.Tenant.Id, MembershipRole.Assistant);
            await _api.ChangeHubAsync(async hub =>
                (await hub.Accounts.SingleAsync(a => a.PhoneNumber == assistantPhone)).Email = null);

            var response = await _api.LoginAsync(assistantPhone, TestApi.DefaultPassword);

            await TestApi.AssertProblemAsync(response, HttpStatusCode.Conflict, "Auth.EmailMissing");
        }

        [Fact]
        public async Task When_the_email_provider_fails_the_user_is_told()
        {
            var teacher = await _api.CreateTeacherAsync();
            try
            {
                _api.Emails.FailAll = true;
                var response = await _api.LoginAsync(teacher.Login.Phone, teacher.Login.Password);
                await TestApi.AssertProblemAsync(response, HttpStatusCode.InternalServerError, "Auth.EmailFailed");
            }
            finally
            {
                _api.Emails.FailAll = false;
            }
        }

        [Fact]
        public async Task The_login_code_is_stored_only_as_a_hash()
        {
            var teacher = await _api.CreateTeacherAsync();
            await PasswordStepAsync(teacher.Login);
            var code = _api.Emails.LatestLoginCode(teacher.Login.Email);

            var stored = await _api.ReadHubAsync(hub =>
                hub.Accounts.Where(a => a.PhoneNumber == teacher.Login.Phone).Select(a => a.LoginCodeHash).SingleAsync());

            Assert.Equal(SecureCode.Hash(code), stored);
            Assert.DoesNotContain(code, stored!);
        }

        [Fact]
        public async Task A_challenge_token_is_not_a_login_token()
        {
            var admin = await _api.AdminLoginDetailsAsync();
            var login = await PasswordStepAsync(admin);

            // The challenge token only proves the password step. It must not open any protected endpoint.
            var response = await _api.WithToken(login.ChallengeToken!).GetAsync("/api/admin/tenants");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Theory]
        [InlineData("not-a-token")]
        [InlineData("")]
        public async Task A_fake_challenge_token_is_refused(string fakeToken)
        {
            var response = await TestApi.PostAsync(_api.Anonymous(), "/api/auth/two-factor/verify",
                new { challengeToken = fakeToken, code = "123456" });

            Assert.True(
                response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.BadRequest,
                $"Unexpected status {(int)response.StatusCode}");
        }

        [Fact]
        public async Task An_expired_challenge_token_is_refused()
        {
            var teacher = await _api.CreateTeacherAsync();
            var login = await PasswordStepAsync(teacher.Login);
            var code = _api.Emails.LatestLoginCode(teacher.Login.Email);

            try
            {
                // The challenge is valid for 10 minutes.
                _fixture.Clock.Offset = TimeSpan.FromMinutes(11);
                var response = await _api.VerifyTwoFactorAsync(login.ChallengeToken!, code);

                await TestApi.AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Auth.InvalidChallenge");
            }
            finally
            {
                _fixture.Clock.Offset = TimeSpan.Zero;
            }
        }

        // ---------- Forgot password ----------

        [Fact]
        public async Task Forgot_password_emails_a_code_that_sets_a_new_password()
        {
            var teacher = await _api.CreateTeacherAsync();
            var oldSession = await _api.LoginStaffAsync(teacher.Login);

            // The login just emailed a code; a second email is allowed only after 60 seconds.
            _fixture.Clock.Offset = TimeSpan.FromSeconds(61);
            HttpResponseMessage forgot;
            try
            {
                forgot = await TestApi.PostAsync(_api.Anonymous(), "/api/auth/forgot-password",
                    new ForgotPasswordRequest { PhoneNumber = teacher.Login.Phone });
            }
            finally
            {
                _fixture.Clock.Offset = TimeSpan.Zero;
            }
            Assert.Equal(HttpStatusCode.NoContent, forgot.StatusCode);
            Assert.StartsWith("إعادة تعيين", _api.Emails.SentTo(teacher.Login.Email).Last().Subject);

            await _api.AcceptEmailedInviteAsync(teacher.Login.Phone, teacher.Login.Email, "BrandNewPass9");

            Assert.Equal(HttpStatusCode.Unauthorized, (await _api.LoginAsync(teacher.Login.Phone, teacher.Login.Password)).StatusCode);
            await _api.LoginStaffAsync(teacher.Login with { Password = "BrandNewPass9" });

            // Sessions from before the reset stop working.
            var refresh = await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh",
                new RefreshRequest { RefreshToken = oldSession.RefreshToken });
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }

        [Fact]
        public async Task Forgot_password_gives_the_same_answer_for_unknown_numbers_and_sends_nothing()
        {
            var unknownPhone = TestApi.NextPhone();

            var response = await TestApi.PostAsync(_api.Anonymous(), "/api/auth/forgot-password",
                new ForgotPasswordRequest { PhoneNumber = unknownPhone });

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Empty(_api.Emails.SentTo(TestApi.EmailFor(unknownPhone)));
        }

        [Fact]
        public async Task Forgot_password_cannot_flood_an_inbox()
        {
            var teacher = await _api.CreateTeacherAsync();
            var before = _api.Emails.SentTo(teacher.Login.Email).Count;

            // Creating the teacher emailed a login code; start after the 60-second wait.
            _fixture.Clock.Offset = TimeSpan.FromSeconds(61);
            try
            {
                for (var i = 0; i < 5; i++)
                    await TestApi.PostAsync(_api.Anonymous(), "/api/auth/forgot-password", new ForgotPasswordRequest { PhoneNumber = teacher.Login.Phone });
            }
            finally
            {
                _fixture.Clock.Offset = TimeSpan.Zero;
            }

            Assert.Equal(before + 1, _api.Emails.SentTo(teacher.Login.Email).Count);
        }

        // ---------- Invites and emails set by others ----------

        [Fact]
        public async Task The_teacher_sets_a_new_first_password_for_an_assistant()
        {
            var teacher = await _api.CreateTeacherAsync();
            var (assistant, _, assistantDto) = await _api.CreateAssistantAsync(teacher);

            var reset = await _api.TeacherClient(teacher).PutAsJsonAsync($"/api/assistants/{assistantDto.Id}/password",
                new ResetPasswordRequest { NewPassword = "TeacherChose9" });
            Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

            Assert.Equal(HttpStatusCode.Unauthorized, (await _api.LoginAsync(assistant.Username!, assistant.Password)).StatusCode);
            var session = await _api.LoginStaffAsync(assistant with { Password = "TeacherChose9" });
            Assert.True(session.Account.MustChangePassword);
        }

        [Fact]
        public async Task Adding_a_known_person_cannot_change_the_email_of_an_activated_account()
        {
            // The teacher of another subject adds an existing assistant, with another email.
            var first = await _api.CreateTeacherAsync();
            var (assistant, _, _) = await _api.CreateAssistantAsync(first);
            var second = await _api.CreateTeacherAsync();

            var response = await TestApi.PostAsync(_api.TeacherClient(second), "/api/assistants", new CreateAssistantRequest
            {
                FullName = "Same person",
                PhoneNumber = assistant.Phone,
                Email = "attacker@evil.test",
                Username = "attacker-name",
                Password = "Attacker123",
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True((await TestApi.ReadAsync<CreateAssistantResponse>(response)).ExistingAccount);

            var stored = await _api.ReadHubAsync(hub =>
                hub.Accounts.Where(a => a.PhoneNumber == assistant.Phone).Select(a => a.Email).SingleAsync());
            Assert.Equal(assistant.Email, stored);
            Assert.Empty(_api.Emails.SentTo("attacker@evil.test"));

            // The person's own password still works and the attacker's does not.
            Assert.Equal(HttpStatusCode.Unauthorized, (await _api.LoginAsync(assistant.Phone, "Attacker123")).StatusCode);
            await _api.LoginStaffAsync(assistant);
        }
    }
}
