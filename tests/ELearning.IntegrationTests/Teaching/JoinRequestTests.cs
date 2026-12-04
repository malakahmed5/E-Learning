using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs.Join;
using ELearning.Shared.DTOs.Teaching;
using System.Net;
using System.Net.Http.Json;

namespace ELearning.IntegrationTests.Teaching
{
    // Students sign up on the teacher's link and the staff approve them (decision D2.3).
    [Collection(ApiCollection.Name)]
    public class JoinRequestTests
    {
        private readonly TestApi _api;

        public JoinRequestTests(ApiFixture fixture)
        {
            _api = new TestApi(fixture);
        }

        private static JoinRequestForm Form(string phone, int gradeLevel = 1, int? groupId = null)
        {
            return new JoinRequestForm
            {
                FullName = "New " + phone,
                PhoneNumber = phone,
                Email = phone + "@join.test",
                ParentName = "Parent " + phone,
                ParentWhatsApp = "01155501234",
                ParentConsent = true,
                GradeLevel = gradeLevel,
                PreferredGroupId = groupId,
            };
        }

        [Fact]
        public async Task A_student_signs_up_without_login_and_an_assistant_approves_into_a_group()
        {
            var teacher = await _api.CreateTeacherAsync();
            var group = await _api.CreateGroupAsync(_api.TeacherClient(teacher));
            var (_, session, _) = await _api.CreateAssistantAsync(teacher);
            var assistant = _api.WithToken(session.AccessToken);
            var phone = TestApi.NextPhone();

            // The public form lists the groups with their lesson times.
            var groups = await TestApi.ReadAsync<List<PublicGroupDto>>(await _api.Anonymous().GetAsync($"/api/public/teachers/{teacher.Tenant.Slug}/groups"));
            Assert.Contains(groups, g => g.Id == group.Id && g.LessonTimes.Count == 2);

            var submit = await TestApi.PostAsync(_api.Anonymous(), $"/api/public/teachers/{teacher.Tenant.Slug}/join", Form(phone, groupId: group.Id));
            Assert.Equal(HttpStatusCode.NoContent, submit.StatusCode);

            // Sending again while waiting is refused.
            var again = await TestApi.PostAsync(_api.Anonymous(), $"/api/public/teachers/{teacher.Tenant.Slug}/join", Form(phone));
            await TestApi.AssertProblemAsync(again, HttpStatusCode.Conflict, "Join.AlreadyRequested");

            var waiting = await TestApi.ReadAsync<List<JoinRequestDto>>(await assistant.GetAsync("/api/join-requests"));
            var request = Assert.Single(waiting);
            Assert.Equal(group.Id, request.PreferredGroupId);
            Assert.Contains("*", request.ParentWhatsApp);

            var approve = await TestApi.PostAsync(assistant, $"/api/join-requests/{request.Id}/approve", new ApproveJoinRequest { GroupId = group.Id });
            var student = await TestApi.ReadAsync<StudentDto>(approve);
            Assert.Equal(phone, student.PhoneNumber);
            Assert.Equal(phone + "@join.test", student.Email);
            Assert.Empty(await TestApi.ReadAsync<List<JoinRequestDto>>(await assistant.GetAsync("/api/join-requests")));

            // Now the phone belongs to a student, so the form refuses it.
            var registered = await TestApi.PostAsync(_api.Anonymous(), $"/api/public/teachers/{teacher.Tenant.Slug}/join", Form(phone));
            await TestApi.AssertProblemAsync(registered, HttpStatusCode.Conflict, "Join.AlreadyStudent");
        }

        [Fact]
        public async Task A_request_can_be_rejected_and_needs_a_group_of_the_same_grade()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var gradeTwo = await _api.CreateGroupAsync(client, gradeLevel: 2);
            await TestApi.PostAsync(_api.Anonymous(), $"/api/public/teachers/{teacher.Tenant.Slug}/join", Form(TestApi.NextPhone(), gradeLevel: 1));
            var request = Assert.Single(await TestApi.ReadAsync<List<JoinRequestDto>>(await client.GetAsync("/api/join-requests")));

            var wrongGrade = await TestApi.PostAsync(client, $"/api/join-requests/{request.Id}/approve", new ApproveJoinRequest { GroupId = gradeTwo.Id });
            await TestApi.AssertProblemAsync(wrongGrade, HttpStatusCode.BadRequest, "Student.GroupGradeMismatch");

            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/join-requests/{request.Id}/reject", null)).StatusCode);
            Assert.Empty(await TestApi.ReadAsync<List<JoinRequestDto>>(await client.GetAsync("/api/join-requests")));
        }

        [Fact]
        public async Task An_unknown_or_turned_off_teacher_has_no_form()
        {
            var unknown = await _api.Anonymous().GetAsync("/api/public/teachers/nobody-here/groups");
            await TestApi.AssertProblemAsync(unknown, HttpStatusCode.NotFound, "Tenant.NotFound");
        }
    }
}
