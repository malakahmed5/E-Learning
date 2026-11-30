using ELearning.Services.Admin;
using ELearning.Shared.Security;
using ELearning.Shared.Validation;

namespace ELearning.UnitTests.Rules
{
    // White-box tests of small rules added with the owner's decisions (usernames, permissions, teacher pictures and domains).
    public class Step3RulesTests
    {
        // ---------- Usernames ----------

        [Theory]
        [InlineData("admin", "admin")]
        [InlineData("Ahmed.Physics", "ahmed.physics")]
        [InlineData("  sara_2 ", "sara_2")]
        [InlineData("mr-ahmed", "mr-ahmed")]
        [InlineData("abc", "abc")]
        public void Good_usernames_are_saved_in_lower_case(string input, string expected)
        {
            Assert.True(LoginNames.TryNormalizeUsername(input, out var username));
            Assert.Equal(expected, username);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("ab")] // too short
        [InlineData("a234567890123456789012345678901")] // 31 letters: too long
        [InlineData(".ahmed")] // must start with a letter or digit
        [InlineData("ahmed hassan")] // no spaces
        [InlineData("أحمد")] // English letters only
        [InlineData("ahmed@site")] // looks like an email
        [InlineData("01012345678x!")]
        public void Bad_usernames_are_refused(string? input)
        {
            Assert.False(LoginNames.TryNormalizeUsername(input, out _));
            Assert.False(new UsernameAttribute().IsValid(input ?? "x"));
        }

        [Fact]
        public void An_empty_username_field_is_left_to_the_Required_rule()
        {
            Assert.True(new UsernameAttribute().IsValid(null));
        }

        // ---------- Assistant permissions ----------

        [Fact]
        public void All_permissions_is_63_so_old_assistants_keep_everything()
        {
            Assert.Equal(63, (int)AssistantPermission.All);
            Assert.Equal(6, AssistantPermissions.Each.Length);
        }

        [Fact]
        public void Permissions_go_to_names_and_back_without_change()
        {
            var some = AssistantPermission.Students | AssistantPermission.Attendance | AssistantPermission.Codes;

            var names = AssistantPermissions.ToNames(some);

            Assert.Equal(["Students", "Attendance", "Codes"], names);
            Assert.Equal(some, AssistantPermissions.FromNames(names));
        }

        [Fact]
        public void Unknown_names_and_the_word_All_are_ignored()
        {
            Assert.Equal(AssistantPermission.Payments, AssistantPermissions.FromNames(["Payments", "DeleteEverything", "All", "payments"]));
        }

        [Fact]
        public void An_empty_list_means_no_permissions_but_a_missing_list_means_all()
        {
            Assert.Equal(AssistantPermission.None, AssistantPermissions.FromNames([]));
            Assert.Equal(AssistantPermission.All, AssistantPermissions.FromNames(null));
        }

        // ---------- Teacher pictures ----------

        [Fact]
        public void Pictures_are_recognised_by_their_first_bytes()
        {
            byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];
            byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00];
            byte[] webp = [0x52, 0x49, 0x46, 0x46, 0x00, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50, 0x00];

            Assert.Equal("image/png", BrandingService.DetectImageType(png));
            Assert.Equal("image/jpeg", BrandingService.DetectImageType(jpeg));
            Assert.Equal("image/webp", BrandingService.DetectImageType(webp));
        }

        [Fact]
        public void A_file_that_only_pretends_to_be_a_picture_is_refused()
        {
            var html = "<html><script>alert(1)</script></html>"u8.ToArray();
            byte[] tooShort = [0x89, 0x50];

            Assert.Null(BrandingService.DetectImageType(html));
            Assert.Null(BrandingService.DetectImageType(tooShort));
            Assert.Null(BrandingService.DetectImageType([]));
        }

        // ---------- Teacher domains ----------

        [Theory]
        [InlineData("mr-ahmed.com", "mr-ahmed.com")]
        [InlineData("  WWW.Mr-Ahmed.COM ", "mr-ahmed.com")]
        [InlineData("mr-ahmed.com:443", "mr-ahmed.com")]
        [InlineData("www.mr-ahmed.com:8080", "mr-ahmed.com")]
        public void Domains_are_compared_without_www_port_or_capitals(string input, string expected)
        {
            Assert.Equal(expected, BrandingService.NormalizeDomain(input));
        }
    }
}
