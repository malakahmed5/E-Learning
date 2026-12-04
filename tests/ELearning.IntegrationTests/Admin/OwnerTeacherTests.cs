using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Ai;
using ELearning.Shared.DTOs.Codes;
using ELearning.Shared.DTOs.Messaging;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace ELearning.IntegrationTests.Admin
{
    // Module 11 (docs/16: O2, O4, O8): growth, packages almost used up, and a teacher's full page.
    [Collection(ApiCollection.Name)]
    public class OwnerTeacherTests
    {
        private readonly TestApi _api;

        public OwnerTeacherTests(ApiFixture fixture)
        {
            _api = new TestApi(fixture);
        }

        [Fact]
        public async Task The_page_shows_numbers_packages_groups_and_students_without_the_parents_number()
        {
            var teacher = await _api.CreateTeacherAsync();
            var (student, client) = await _api.NewLoggedInStudentAsync(teacher);
            await TestApi.RedeemAsync(client, await _api.NewCodeAsync(CodeKind.Subscription30));
            var (_, _, assistant) = await _api.CreateAssistantAsync(teacher);
            var admin = await _api.AdminClientAsync();
            var url = $"/api/admin/dashboard/teachers/{teacher.Tenant.Id}";

            var page = await TestApi.ReadAsync<OwnerTeacherDto>(await admin.GetAsync(url));
            Assert.Null(page.AiPackage);
            Assert.Null(page.WhatsAppPackage);
            Assert.Equal((1, 1, 1, 50m), (page.Students, page.ActiveSubscriptions, page.PaidCodesUsed, page.Income));
            Assert.Contains(assistant.FullName, page.Assistants);
            Assert.Equal(1, Assert.Single(page.Groups!).Students);
            var row = Assert.Single(page.StudentList);
            Assert.Equal(student.FullName, row.FullName);
            Assert.True(row.HasDevice);
            Assert.False(row.DeviceLocked);
            Assert.Equal(12, page.Months.Count);
            Assert.Equal((1, 1), (page.Months[^1].NewStudents, page.Months[^1].PaidCodes));
            // O4: nothing about the parent.
            Assert.DoesNotContain("parent", await (await admin.GetAsync(url)).Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

            var ai = await TestApi.ReadAsync<AiPlanDto>(await TestApi.PostAsync(admin, "/api/admin/ai/plans", new SaveAiPlanRequest { Name = "ذكاء", Price = 200, QuestionsPerMonth = 10, GradingsPerMonth = 10 }));
            await TestApi.PostAsync(admin, $"/api/admin/ai/teachers/{teacher.Tenant.Id}/activate", new ActivateAiPlanRequest { PlanId = ai.Id });
            var wa = await TestApi.ReadAsync<MessagePlanDto>(await TestApi.PostAsync(admin, "/api/admin/whatsapp/plans", new SaveMessagePlanRequest { Name = "رسايل", Price = 75, MessagesPerMonth = 100 }));
            await TestApi.PostAsync(admin, $"/api/admin/whatsapp/teachers/{teacher.Tenant.Id}/activate", new ActivateMessagePlanRequest { PlanId = wa.Id });
            page = await TestApi.ReadAsync<OwnerTeacherDto>(await admin.GetAsync(url));
            Assert.Equal(200m, page.AiPackage!.Price);
            Assert.Equal(75m, page.WhatsAppPackage!.Price);
            // Packages are not the owner's income (O5).
            Assert.Equal(50m, page.Income);
        }

        [Fact]
        public async Task A_package_with_eighty_percent_used_is_an_alert()
        {
            var teacher = await _api.CreateTeacherAsync();
            var admin = await _api.AdminClientAsync();
            var plan = await TestApi.ReadAsync<MessagePlanDto>(await TestApi.PostAsync(admin, "/api/admin/whatsapp/plans", new SaveMessagePlanRequest { Name = "رسايل", Price = 5, MessagesPerMonth = 10 }));
            await TestApi.PostAsync(admin, $"/api/admin/whatsapp/teachers/{teacher.Tenant.Id}/activate", new ActivateMessagePlanRequest { PlanId = plan.Id });

            async Task<List<PackageAlertDto>> AlertsAfterAsync(int used)
            {
                await _api.ChangeHubAsync(async hub => (await hub.MessageSubscriptions.SingleAsync(s => s.TenantId == teacher.Tenant.Id)).MessagesUsed = used);
                var growth = await TestApi.ReadAsync<OwnerGrowthDto>(await admin.GetAsync("/api/admin/dashboard/growth"));
                Assert.Equal(12, growth.Months.Count);
                return growth.Alerts.Where(a => a.TenantId == teacher.Tenant.Id).ToList();
            }

            Assert.Empty(await AlertsAfterAsync(7));
            Assert.Equal("Messages", Assert.Single(await AlertsAfterAsync(8)).Kind);
        }

        [Fact]
        public async Task Only_the_owner_opens_it()
        {
            var teacher = await _api.CreateTeacherAsync();
            Assert.Equal(HttpStatusCode.Forbidden, (await _api.TeacherClient(teacher).GetAsync($"/api/admin/dashboard/teachers/{teacher.Tenant.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await _api.TeacherClient(teacher).GetAsync("/api/admin/dashboard/growth")).StatusCode);
            await TestApi.AssertProblemAsync(await (await _api.AdminClientAsync()).GetAsync("/api/admin/dashboard/teachers/999999"), HttpStatusCode.NotFound, "Owner.TeacherNotFound");
        }
    }
}
