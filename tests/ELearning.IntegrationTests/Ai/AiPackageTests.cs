using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs.Ai;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;

namespace ELearning.IntegrationTests.Ai
{
    // Module 6 (docs/13: A2–A8): monthly AI packages set by the owner and turned on for a teacher.
    [Collection(ApiCollection.Name)]
    public class AiPackageTests
    {
        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public AiPackageTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private async Task<AiPlanDto> NewPlanAsync(HttpClient owner, string name, int questions = 300, int gradings = 1000, decimal price = 200)
        {
            var response = await TestApi.PostAsync(owner, "/api/admin/ai/plans", new SaveAiPlanRequest { Name = name, Price = price, QuestionsPerMonth = questions, GradingsPerMonth = gradings });
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return await TestApi.ReadAsync<AiPlanDto>(response);
        }

        [Fact]
        public async Task The_owner_sets_packages_and_turns_one_on_for_a_teacher_for_a_month()
        {
            var owner = await _api.AdminClientAsync();
            var teacher = await _api.CreateTeacherAsync();
            var plan = await NewPlanAsync(owner, "الباقة الصغيرة " + Guid.NewGuid().ToString("N")[..6], questions: 300, gradings: 1000);

            // Nothing yet: the teacher sees no package.
            var client = _api.TeacherClient(teacher);
            Assert.Null((await TestApi.ReadAsync<AiStatusDto>(await client.GetAsync("/api/ai/status"))).Current);

            var activated = await TestApi.ReadAsync<AiTeacherDto>(await TestApi.PostAsync(owner, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = plan.Id, Note = "تجربة" }));
            Assert.Equal(plan.Name, activated.Current!.PlanName);
            Assert.Equal("Owner", activated.Current.Source);
            Assert.Equal(30, (activated.Current.EndsAt - activated.Current.StartsAt).TotalDays, 3);

            var status = await TestApi.ReadAsync<AiStatusDto>(await client.GetAsync("/api/ai/status"));
            Assert.Equal(300, status.Current!.QuestionsLimit);
            Assert.Equal(0, status.Current.QuestionsUsed);
            Assert.Equal(1000, status.Current.GradingsLimit);

            // Changing the package later does not change the month already given (amounts were copied).
            await owner.PutAsJsonAsync($"/api/admin/ai/plans/{plan.Id}", new SaveAiPlanRequest { Name = plan.Name, Price = 250, QuestionsPerMonth = 50, GradingsPerMonth = 50 });
            Assert.Equal(300, (await TestApi.ReadAsync<AiStatusDto>(await client.GetAsync("/api/ai/status"))).Current!.QuestionsLimit);

            var plans = await TestApi.ReadAsync<List<AiPlanDto>>(await owner.GetAsync("/api/admin/ai/plans"));
            Assert.Equal(1, plans.Single(p => p.Id == plan.Id).ActiveTeachers);
        }

        [Fact]
        public async Task A_new_month_replaces_the_running_one_and_the_owner_can_stop_it()
        {
            var owner = await _api.AdminClientAsync();
            var teacher = await _api.CreateTeacherAsync();
            var small = await NewPlanAsync(owner, "صغيرة " + Guid.NewGuid().ToString("N")[..6], questions: 10);
            var big = await NewPlanAsync(owner, "كبيرة " + Guid.NewGuid().ToString("N")[..6], questions: 500);

            await TestApi.PostAsync(owner, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = small.Id });
            await TestApi.PostAsync(owner, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = big.Id });
            var status = await TestApi.ReadAsync<AiStatusDto>(await _api.TeacherClient(teacher).GetAsync("/api/ai/status"));
            Assert.Equal(500, status.Current!.QuestionsLimit);
            var running = await _api.ReadHubAsync(hub => hub.AiSubscriptions.CountAsync(s => s.TenantId == teacher.Tenant.Id && s.EndedEarlyAt == null));
            Assert.Equal(1, running);

            Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/admin/ai/teachers/{teacher.Tenant.Id}/stop", null)).StatusCode);
            Assert.Null((await TestApi.ReadAsync<AiStatusDto>(await _api.TeacherClient(teacher).GetAsync("/api/ai/status"))).Current);
            await TestApi.AssertProblemAsync(await owner.PostAsync($"/api/admin/ai/teachers/{teacher.Tenant.Id}/stop", null), HttpStatusCode.NotFound, "Ai.NothingToStop");

            // The owner's actions are in the platform log.
            var logged = await _api.ReadHubAsync(hub => hub.AuditLogs.Where(l => l.EntityName == "Tenant" && l.EntityId == teacher.Tenant.Id.ToString()).Select(l => l.Action).ToListAsync());
            Assert.Contains("AiPlanActivated", logged);
            Assert.Contains("AiPlanStopped", logged);
        }

        [Fact]
        public async Task The_month_ends_after_thirty_days()
        {
            var owner = await _api.AdminClientAsync();
            var teacher = await _api.CreateTeacherAsync();
            var plan = await NewPlanAsync(owner, "شهر " + Guid.NewGuid().ToString("N")[..6]);
            await TestApi.PostAsync(owner, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = plan.Id });

            // Move the month's dates back instead of the clock (the teacher's login token keeps working).
            await _api.ChangeHubAsync(async hub =>
            {
                var month = await hub.AiSubscriptions.SingleAsync(s => s.TenantId == teacher.Tenant.Id);
                month.StartsAt = month.StartsAt.AddDays(-31);
                month.EndsAt = month.EndsAt.AddDays(-31);
            });
            Assert.Null((await TestApi.ReadAsync<AiStatusDto>(await _api.TeacherClient(teacher).GetAsync("/api/ai/status"))).Current);
        }

        [Fact]
        public async Task A_hidden_package_cannot_be_given_and_wrong_ids_are_refused()
        {
            var owner = await _api.AdminClientAsync();
            var teacher = await _api.CreateTeacherAsync();
            var plan = await NewPlanAsync(owner, "قديمة " + Guid.NewGuid().ToString("N")[..6]);
            await owner.PutAsJsonAsync($"/api/admin/ai/plans/{plan.Id}", new SaveAiPlanRequest { Name = plan.Name, Price = plan.Price, QuestionsPerMonth = 1, GradingsPerMonth = 1, IsActive = false });

            await TestApi.AssertProblemAsync(await TestApi.PostAsync(owner, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = plan.Id }), HttpStatusCode.Conflict, "Ai.PlanHidden");
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(owner, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = 999999 }), HttpStatusCode.NotFound, "Ai.PlanNotFound");
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(owner, "/api/admin/ai/teachers/999999/activate", new ActivateAiPlanRequest { PlanId = plan.Id }), HttpStatusCode.NotFound, "Ai.TeacherNotFound");
            Assert.Equal(HttpStatusCode.BadRequest, (await TestApi.PostAsync(owner, "/api/admin/ai/plans", new SaveAiPlanRequest { Name = "x", Price = -1 })).StatusCode);
        }

        [Fact]
        public async Task Only_the_owner_manages_packages_and_only_the_teacher_sees_who_used_how_much()
        {
            var owner = await _api.AdminClientAsync();
            var teacher = await _api.CreateTeacherAsync();
            var plan = await NewPlanAsync(owner, "خاصة " + Guid.NewGuid().ToString("N")[..6]);
            await TestApi.PostAsync(owner, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = plan.Id });

            var teacherClient = _api.TeacherClient(teacher);
            Assert.Equal(HttpStatusCode.Forbidden, (await teacherClient.GetAsync("/api/admin/ai/plans")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await TestApi.PostAsync(teacherClient, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = plan.Id })).StatusCode);

            // An assistant with the Exams permission sees the package, but not the per-person list.
            var (_, session, _) = await _api.CreateAssistantAsync(teacher);
            var assistant = await TestApi.ReadAsync<AiStatusDto>(await _api.WithToken(session.AccessToken).GetAsync("/api/ai/status"));
            Assert.NotNull(assistant.Current);
            Assert.Empty(assistant.People);

            // A student cannot see it.
            var (_, student) = await _api.NewLoggedInStudentAsync(teacher);
            Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync("/api/ai/status")).StatusCode);
        }
    }
}
