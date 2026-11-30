using ELearning.Services.Email;
using ELearning.Services.Security;

namespace ELearning.UnitTests.Email
{
    public class EmailTests
    {
        [Theory]
        [InlineData("mona.ahmed@gmail.com", "mo***@gmail.com")]
        [InlineData("a@b.com", "a***@b.com")]
        [InlineData("not-an-email", "***")]
        public void Email_addresses_are_shown_with_hidden_letters(string email, string expected)
        {
            Assert.Equal(expected, Mailer.MaskEmail(email));
        }

        [Fact]
        public void Emails_are_stored_in_lower_case_without_spaces()
        {
            Assert.Equal("mona@gmail.com", Mailer.Normalize("  Mona@Gmail.COM "));
        }

        [Fact]
        public void A_login_code_is_six_digits_and_changes_every_time()
        {
            var codes = Enumerable.Range(0, 50).Select(_ => SecureCode.GenerateDigits(6)).ToList();

            Assert.All(codes, code => Assert.Matches(@"^\d{6}$", code));
            Assert.True(codes.Distinct().Count() > 45);
        }

        [Fact]
        public void Names_cannot_inject_html_into_an_email()
        {
            var message = EmailTemplates.LoginCode("x@y.com", "<script>alert(1)</script>", "123456", 10);

            Assert.DoesNotContain("<script>", message.Html);
            Assert.Contains("&lt;script&gt;", message.Html);
            Assert.Contains("123456", message.Text);
        }

        [Fact]
        public void Every_email_has_the_code_in_both_the_html_and_the_text()
        {
            var expires = new DateTime(2027, 9, 8, 0, 0, 0, DateTimeKind.Utc);
            var messages = new[]
            {
                EmailTemplates.LoginCode("a@b.com", "Mona", "048213", 10),
                EmailTemplates.PasswordReset("a@b.com", "Mona", "K7QM-2XRF-9TPA", 60),
                EmailTemplates.SubscriptionCode("a@b.com", "K7QM-2XRF-9TPA", 30, expires),
            };

            foreach (var message in messages)
            {
                Assert.Equal("a@b.com", message.To);
                Assert.False(string.IsNullOrWhiteSpace(message.Subject));
                var code = message.Text.Contains("048213") ? "048213" : "K7QM-2XRF-9TPA";
                Assert.Contains(code, message.Html);
                Assert.Contains(code, message.Text);
            }
        }
    }
}
