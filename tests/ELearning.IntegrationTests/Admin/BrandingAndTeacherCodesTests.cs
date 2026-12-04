using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Codes;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace ELearning.IntegrationTests.Admin
{
    // Decisions D1.4 (teacher profile, logo, own domain) and D3.3 (teachers selling the owner's codes).
    [Collection(ApiCollection.Name)]
    public class BrandingAndTeacherCodesTests
    {
        // The smallest valid PNG file (1x1 pixel).
        private static readonly byte[] TinyPng = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");

        private readonly TestApi _api;

        public BrandingAndTeacherCodesTests(ApiFixture fixture)
        {
            _api = new TestApi(fixture);
        }

        private static MultipartFormDataContent FileForm(byte[] data, string fileName)
        {
            var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(data);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", fileName);
            return form;
        }

        // ---------- Profile ----------

        [Fact]
        public async Task The_teacher_sets_a_profile_and_logo_that_the_public_link_shows()
        {
            var teacher = await _api.CreateTeacherAsync("Mr Branding");
            var client = _api.TeacherClient(teacher);

            await client.PutAsJsonAsync("/api/branding", new SaveTeacherProfileRequest { Subject = "Physics", Bio = "Ten years teaching." });
            var upload = await client.PutAsync("/api/branding/images/logo", FileForm(TinyPng, "logo.png"));
            var profile = await TestApi.ReadAsync<TeacherProfileDto>(upload);
            Assert.NotNull(profile.LogoUrl);

            var branding = await TestApi.ReadAsync<TenantBrandingDto>(await _api.Anonymous().GetAsync($"/api/auth/tenants/{teacher.Tenant.Slug}"));
            Assert.Equal("Physics", branding.Subject);
            Assert.Equal("Ten years teaching.", branding.Bio);
            Assert.Equal(profile.LogoUrl, branding.LogoUrl);

            var image = await _api.Anonymous().GetAsync(profile.LogoUrl);
            Assert.Equal(HttpStatusCode.OK, image.StatusCode);
            Assert.Equal("image/png", image.Content.Headers.ContentType!.MediaType);
            Assert.Equal(TinyPng, await image.Content.ReadAsByteArrayAsync());
        }

        [Fact]
        public async Task Only_real_small_pictures_are_accepted_and_only_the_teacher_edits_the_profile()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);

            // A text file named .png is refused: the type is read from the file itself.
            var fake = await client.PutAsync("/api/branding/images/photo", FileForm("<script>alert(1)</script>"u8.ToArray(), "photo.png"));
            await TestApi.AssertProblemAsync(fake, HttpStatusCode.BadRequest, "Branding.ImageType");

            var (_, session, _) = await _api.CreateAssistantAsync(teacher);
            Assert.Equal(HttpStatusCode.Forbidden, (await _api.WithToken(session.AccessToken).GetAsync("/api/branding")).StatusCode);
        }

        [Fact]
        public async Task The_owner_gives_a_teacher_an_own_domain_that_the_website_can_look_up()
        {
            var teacher = await _api.CreateTeacherAsync("Mr Domain");
            var other = await _api.CreateTeacherAsync();
            var admin = await _api.AdminClientAsync();
            var domain = teacher.Tenant.Slug + ".example.com";

            Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/admin/tenants/{teacher.Tenant.Id}/domain", new SetCustomDomainRequest { CustomDomain = domain.ToUpperInvariant() })).StatusCode);

            var found = await TestApi.ReadAsync<TenantBrandingDto>(await _api.Anonymous().GetAsync($"/api/auth/tenants/by-domain?host=www.{domain}:443"));
            Assert.Equal(teacher.Tenant.Slug, found.Slug);

            var taken = await admin.PutAsJsonAsync($"/api/admin/tenants/{other.Tenant.Id}/domain", new SetCustomDomainRequest { CustomDomain = domain });
            await TestApi.AssertProblemAsync(taken, HttpStatusCode.Conflict, "Branding.DomainTaken");
        }

        // ---------- Teachers selling codes ----------

        [Fact]
        public async Task Codes_given_to_a_teacher_are_seen_and_handed_out_only_there_and_work_only_there()
        {
            var seller = await _api.CreateTeacherAsync();
            var otherTeacher = await _api.CreateTeacherAsync();
            var admin = await _api.AdminClientAsync();

            var batch = await TestApi.ReadAsync<GeneratedBatchDto>(await TestApi.PostAsync(admin, "/api/admin/codes/batches",
                new GenerateCodesRequest { Type = CodeKind.Subscription30, Count = 2, AssignedTenantId = seller.Tenant.Id }));

            var sellerClient = _api.TeacherClient(seller);
            var mine = await TestApi.ReadAsync<PaginatedResult<CodeDto>>(await sellerClient.GetAsync("/api/codes"));
            Assert.Equal(2, mine.Count);
            var others = await TestApi.ReadAsync<PaginatedResult<CodeDto>>(await _api.TeacherClient(otherTeacher).GetAsync($"/api/codes?assignedTenantId={seller.Tenant.Id}"));
            Assert.Equal(0, others.Count);

            var code = mine.Data.First();
            Assert.Equal(HttpStatusCode.NoContent, (await TestApi.PostAsync(sellerClient, $"/api/codes/{code.Id}/hand-out", new HandOutCodeRequest { Note = "Omar, Saturday group" })).StatusCode);
            var stats = await TestApi.ReadAsync<TeacherCodeStatsDto>(await sellerClient.GetAsync("/api/codes/stats"));
            Assert.Equal(2, stats.Assigned);
            Assert.Equal(1, stats.HandedOut);

            // A student of another teacher cannot use it; a student of the seller can.
            var (_, otherStudent) = await _api.NewLoggedInStudentAsync(otherTeacher);
            await TestApi.AssertProblemAsync(await TestApi.RedeemAsync(otherStudent, code.Code), HttpStatusCode.Conflict, "Code.OtherTeacher");
            var (_, sellerStudent) = await _api.NewLoggedInStudentAsync(seller);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.RedeemAsync(sellerStudent, code.Code)).StatusCode);

            // The owner sees which teacher each code was given to.
            var ownerView = await TestApi.ReadAsync<PaginatedResult<CodeDto>>(await admin.GetAsync($"/api/admin/codes?batchId={batch.BatchId}"));
            Assert.All(ownerView.Data, c => Assert.Equal(seller.Tenant.DisplayName, c.AssignedTeacher));
        }

        [Fact]
        public async Task An_assistant_needs_the_codes_permission()
        {
            var teacher = await _api.CreateTeacherAsync();
            var (_, session, assistant) = await _api.CreateAssistantAsync(teacher);
            await _api.TeacherClient(teacher).PutAsJsonAsync($"/api/assistants/{assistant.Id}/permissions",
                new ELearning.Shared.DTOs.Teaching.SetPermissionsRequest { Permissions = ["Attendance"] });

            var response = await _api.WithToken(session.AccessToken).GetAsync("/api/codes");

            await TestApi.AssertProblemAsync(response, HttpStatusCode.Forbidden, "Auth.PermissionDenied");
        }
    }
}
