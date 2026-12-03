using ELearning.IntegrationTests.Infrastructure;
using ELearning.Services.Tracking;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Codes;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace ELearning.IntegrationTests.Admin
{
    // Module 11 (docs/16: O5-O7): income from used codes, expenses, net, and students per teacher.
    [Collection(ApiCollection.Name)]
    public class FinanceTests
    {
        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public FinanceTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateOnly Today => LessonCalendar.EgyptToday(_fixture.Clock);

        private async Task<FinanceDto> GetAsync(string query = "")
        {
            var admin = await _api.AdminClientAsync();
            return await TestApi.ReadAsync<FinanceDto>(await admin.GetAsync("/api/admin/finance" + query));
        }

        [Fact]
        public async Task A_paid_code_is_income_when_used_at_the_price_of_that_day_and_a_free_week_is_not()
        {
            var before = await GetAsync();
            var teacher = await _api.CreateTeacherAsync();
            var (student, client) = await _api.NewLoggedInStudentAsync(teacher);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.RedeemAsync(client, await _api.NewCodeAsync(CodeKind.Subscription30))).StatusCode);
            _ = student;

            var after = await GetAsync();
            Assert.Equal(before.Income + 50m, after.Income);
            Assert.Equal(before.PaidCodes + 1, after.PaidCodes);
            Assert.Equal(12, after.Months.Count);
            Assert.Equal(after.Income, after.Months[^1].Income);
            var row = after.Teachers.Single(t => t.TenantId == teacher.Tenant.Id);
            Assert.Equal((1, 1, 1, 50m), (row.Students, row.NewStudents, row.PaidCodes, row.Income));

            // The price is kept with the code, so a later change of the fee leaves old months alone.
            await _api.ChangeHubAsync(async hub =>
            {
                var code = await hub.Codes.SingleAsync(c => c.UsedInTenantId == teacher.Tenant.Id && c.Batch.Type == ELearningHub.Core.Entities.CodeType.Subscription30);
                Assert.Equal(50m, code.UsedPrice);
                code.UsedPrice = 35m;
            });
            Assert.Equal(35m, (await GetAsync()).Teachers.Single(t => t.TenantId == teacher.Tenant.Id).Income);
            var dashboard = await TestApi.ReadAsync<List<DashboardTeacherDto>>(await (await _api.AdminClientAsync()).GetAsync("/api/admin/dashboard/teachers"));
            Assert.Equal(35m, dashboard.Single(t => t.TenantId == teacher.Tenant.Id).ExpectedIncome);
        }

        [Fact]
        public async Task Expenses_lower_the_net_of_their_month_and_can_be_deleted()
        {
            var admin = await _api.AdminClientAsync();
            var before = await GetAsync();
            var added = await TestApi.ReadAsync<ExpenseDto>(await TestApi.PostAsync(admin, "/api/admin/finance/expenses", new SaveExpenseRequest { Date = Today, Title = "سيرفر", Amount = 120.5m }));
            var after = await GetAsync();
            Assert.Equal(before.Expenses + 120.5m, after.Expenses);
            Assert.Equal(after.Income - after.Expenses, after.Net);
            Assert.Contains(after.ExpenseList, e => e.Id == added.Id && e.Title == "سيرفر");

            // Another month does not see it.
            var previous = Today.AddMonths(-1);
            Assert.DoesNotContain((await GetAsync($"?month={previous:yyyy-MM}")).ExpenseList, e => e.Id == added.Id);

            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/finance/expenses/{added.Id}")).StatusCode);
            Assert.Equal(before.Expenses, (await GetAsync()).Expenses);
            await TestApi.AssertProblemAsync(await admin.DeleteAsync($"/api/admin/finance/expenses/{added.Id}"), HttpStatusCode.NotFound, "Finance.ExpenseNotFound");
        }

        [Fact]
        public async Task Wrong_values_are_refused_and_only_the_owner_sees_the_money()
        {
            var admin = await _api.AdminClientAsync();
            Assert.Equal(HttpStatusCode.BadRequest, (await TestApi.PostAsync(admin, "/api/admin/finance/expenses", new SaveExpenseRequest { Date = Today, Title = "x", Amount = 5 })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await TestApi.PostAsync(admin, "/api/admin/finance/expenses", new SaveExpenseRequest { Date = Today, Title = "سيرفر", Amount = 0 })).StatusCode);
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(admin, "/api/admin/finance/expenses", new SaveExpenseRequest { Date = Today.AddDays(9), Title = "سيرفر", Amount = 5 }), HttpStatusCode.BadRequest, "Finance.ExpenseDate");
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/admin/finance?month=dec")).StatusCode);

            var teacher = await _api.CreateTeacherAsync();
            Assert.Equal(HttpStatusCode.Forbidden, (await _api.TeacherClient(teacher).GetAsync("/api/admin/finance")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous().GetAsync("/api/admin/finance")).StatusCode);
        }
    }
}
