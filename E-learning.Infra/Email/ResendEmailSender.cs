using ELearning.Core.Contracts;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace ELearning.Infrastructure.Email
{
    // Sends emails through Resend (https://resend.com/docs/api-reference/emails/send-email).
    public class ResendEmailSender : IEmailSender
    {
        private readonly HttpClient _http;
        private readonly EmailOptions _options;

        public ResendEmailSender(HttpClient http, IOptions<EmailOptions> options)
        {
            _http = http;
            _options = options.Value;
        }

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
            {
                Content = JsonContent.Create(new
                {
                    from = _options.From,
                    to = new[] { message.To },
                    subject = message.Subject,
                    html = message.Html,
                    text = message.Text,
                }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ResendApiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                // Resend explains the problem in the body (wrong key, domain not verified, ...).
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new InvalidOperationException($"Resend refused the email ({(int)response.StatusCode}): {body}");
            }
        }
    }
}
