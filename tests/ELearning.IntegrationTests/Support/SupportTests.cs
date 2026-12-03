using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Support;
using System.Net;

namespace ELearning.IntegrationTests.Support
{
    // Module 11 (docs/16: O3, O9-O12): problems of students and teachers.
    [Collection(ApiCollection.Name)]
    public class SupportTests
    {
        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public SupportTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private static OpenSupportTicketRequest Problem(string target, string subject = "مشكلة") => new() { Target = target, Subject = subject, Text = "تفاصيل المشكلة" };

        private static async Task<SupportThreadDto> OpenAsync(HttpClient client, string target, string subject = "مشكلة")
            => await TestApi.ReadAsync<SupportThreadDto>(await TestApi.PostAsync(client, "/api/support", Problem(target, subject)));

        private static async Task<int> UnreadAsync(HttpClient client, string area = "/api/support")
            => (await TestApi.ReadAsync<SupportUnreadDto>(await client.GetAsync(area + "/unread"))).Count;

        private static async Task<List<SupportTicketDto>> InboxAsync(HttpClient client, string area = "/api/support", string query = "")
            => (await TestApi.ReadAsync<PaginatedResult<SupportTicketDto>>(await client.GetAsync(area + "/inbox" + query))).Data.ToList();

        [Fact]
        public async Task A_lesson_problem_goes_to_the_teacher_and_assistants_and_never_to_the_owner()
        {
            var teacher = await _api.CreateTeacherAsync();
            var teacherClient = _api.TeacherClient(teacher);
            var (_, assistantSession, _) = await _api.CreateAssistantAsync(teacher);
            var assistant = _api.WithToken(assistantSession.AccessToken);
            var (student, client) = await _api.NewLoggedInStudentAsync(teacher);
            var admin = await _api.AdminClientAsync();

            var ticket = await OpenAsync(client, "Teacher");
            Assert.True(ticket.IsMine);
            Assert.Equal(1, await UnreadAsync(teacherClient));
            Assert.Equal(student.FullName, Assert.Single(await InboxAsync(assistant)).OpenedByName);
            Assert.DoesNotContain(await InboxAsync(admin, "/api/admin/support"), t => t.Id == ticket.Id);
            await TestApi.AssertProblemAsync(await admin.GetAsync($"/api/admin/support/{ticket.Id}"), HttpStatusCode.NotFound, "Support.NotFound");

            // The assistant reads and answers; the student is told inside the platform and by email.
            await assistant.GetAsync($"/api/support/{ticket.Id}");
            Assert.Equal(0, await UnreadAsync(teacherClient));
            await TestApi.PostAsync(assistant, $"/api/support/{ticket.Id}/messages", new SendSupportMessageRequest { Text = "راجع <b>الدرس</b> التاني" });
            Assert.Equal(1, await UnreadAsync(client));
            var email = _fixture.Emails.SentTo(student.Email!).Last();
            Assert.Equal("رد جديد من الدعم", email.Subject);
            Assert.Contains("الدرس", email.Text);
            Assert.DoesNotContain("<b>", email.Html);

            var read = await TestApi.ReadAsync<SupportThreadDto>(await client.GetAsync($"/api/support/{ticket.Id}"));
            Assert.Equal([true, false], read.Messages.Select(m => m.FromOpener));
            Assert.Equal(0, await UnreadAsync(client));
        }

        [Fact]
        public async Task A_platform_problem_goes_to_the_owner_only_even_without_a_subscription()
        {
            var teacher = await _api.CreateTeacherAsync();
            var (student, client) = await _api.NewLoggedInStudentAsync(teacher);
            var admin = await _api.AdminClientAsync();
            var ticket = await OpenAsync(client, "Owner", "الكود مش شغال");

            Assert.Empty(await InboxAsync(_api.TeacherClient(teacher)));
            await TestApi.AssertProblemAsync(await _api.TeacherClient(teacher).GetAsync($"/api/support/{ticket.Id}"), HttpStatusCode.NotFound, "Support.NotFound");
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(_api.TeacherClient(teacher), $"/api/support/{ticket.Id}/messages", new SendSupportMessageRequest { Text = "x" }), HttpStatusCode.NotFound, "Support.NotFound");

            var row = (await InboxAsync(admin, "/api/admin/support")).Single(t => t.Id == ticket.Id);
            Assert.Equal((student.FullName, "Student", teacher.Tenant.DisplayName, true), (row.OpenedByName, row.OpenedByRole, row.TenantName, row.Unread));
            var json = await (await admin.GetAsync($"/api/admin/support/{ticket.Id}")).Content.ReadAsStringAsync();
            Assert.DoesNotContain("parent", json, StringComparison.OrdinalIgnoreCase);
            Assert.False((await InboxAsync(admin, "/api/admin/support")).Single(t => t.Id == ticket.Id).Unread);
        }

        [Fact]
        public async Task The_side_that_answers_closes_it_and_a_new_message_opens_it_again()
        {
            var teacher = await _api.CreateTeacherAsync();
            var teacherClient = _api.TeacherClient(teacher);
            var admin = await _api.AdminClientAsync();
            var ticket = await OpenAsync(teacherClient, "Owner");

            await TestApi.AssertProblemAsync(await teacherClient.PostAsync($"/api/support/{ticket.Id}/close", null), HttpStatusCode.NotFound, "Support.NotFound");
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/support/{ticket.Id}/close", null)).StatusCode);
            Assert.True((await TestApi.ReadAsync<SupportThreadDto>(await teacherClient.GetAsync($"/api/support/{ticket.Id}"))).IsClosed);
            Assert.Contains(await InboxAsync(admin, "/api/admin/support", "?closed=true"), t => t.Id == ticket.Id);
            Assert.DoesNotContain(await InboxAsync(admin, "/api/admin/support", "?closed=false"), t => t.Id == ticket.Id);

            var again = await TestApi.ReadAsync<SupportThreadDto>(await TestApi.PostAsync(teacherClient, $"/api/support/{ticket.Id}/messages", new SendSupportMessageRequest { Text = "لسه" }));
            Assert.False(again.IsClosed);
            Assert.True((await InboxAsync(admin, "/api/admin/support", "?closed=false")).Single(t => t.Id == ticket.Id).Unread);
        }

        [Fact]
        public async Task Nobody_else_reads_it_and_a_failed_email_does_not_lose_the_answer()
        {
            var teacher = await _api.CreateTeacherAsync();
            var teacherClient = _api.TeacherClient(teacher);
            var (_, client) = await _api.NewLoggedInStudentAsync(teacher);
            var (_, classmate) = await _api.NewLoggedInStudentAsync(teacher);
            var other = await _api.CreateTeacherAsync();
            var ticket = await OpenAsync(client, "Teacher");

            foreach (var stranger in new[] { classmate, _api.TeacherClient(other) })
            {
                await TestApi.AssertProblemAsync(await stranger.GetAsync($"/api/support/{ticket.Id}"), HttpStatusCode.NotFound, "Support.NotFound");
                await TestApi.AssertProblemAsync(await stranger.PostAsync($"/api/support/{ticket.Id}/close", null), HttpStatusCode.NotFound, "Support.NotFound");
            }
            Assert.Empty(await InboxAsync(_api.TeacherClient(other)));
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/support/inbox")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await teacherClient.GetAsync("/api/admin/support/inbox")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous().GetAsync("/api/support/mine")).StatusCode);

            _fixture.Emails.FailAll = true;
            try
            {
                Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(teacherClient, $"/api/support/{ticket.Id}/messages", new SendSupportMessageRequest { Text = "تمام" })).StatusCode);
            }
            finally
            {
                _fixture.Emails.FailAll = false;
            }
            Assert.Equal(1, await UnreadAsync(client));
        }

        [Fact]
        public async Task Wrong_problems_are_refused()
        {
            var teacher = await _api.CreateTeacherAsync();
            var teacherClient = _api.TeacherClient(teacher);
            var (_, assistantSession, _) = await _api.CreateAssistantAsync(teacher);
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(teacherClient, "/api/support", Problem("Teacher")), HttpStatusCode.BadRequest, "Support.WrongTarget");
            Assert.Equal(HttpStatusCode.Forbidden, (await TestApi.PostAsync(_api.WithToken(assistantSession.AccessToken), "/api/support", Problem("Owner"))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await TestApi.PostAsync(teacherClient, "/api/support", Problem("Nobody"))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await TestApi.PostAsync(teacherClient, "/api/support", Problem("Owner", "    "))).StatusCode);

            for (var i = 0; i < 10; i++)
                await OpenAsync(teacherClient, "Owner");
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(teacherClient, "/api/support", Problem("Owner")), HttpStatusCode.Conflict, "Support.TooManyOpen");
        }
    }
}
