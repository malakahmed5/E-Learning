using ELearning.Core.Contracts;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;
using System.Text;

namespace ELearning.Infrastructure.Email
{
    // Sends emails through an SMTP server, for example Gmail:
    //   SmtpHost = smtp.gmail.com, SmtpPort = 587, SmtpUser = the Gmail address,
    //   SmtpPassword = a Google "App Password" (16 letters), never the normal Gmail password.
    // Gmail allows about 500 emails a day, which is enough for the pilot.
    public class SmtpEmailSender : IEmailSender
    {
        private readonly EmailOptions _options;

        public SmtpEmailSender(IOptions<EmailOptions> options)
        {
            _options = options.Value;
        }

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            using var mail = new MailMessage
            {
                From = ParseFrom(_options.From, _options.SmtpUser!),
                Subject = message.Subject,
                SubjectEncoding = Encoding.UTF8,
                Body = message.Html,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = true,
            };
            mail.To.Add(message.To);

            // Mail apps that cannot show HTML show this plain text instead.
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.Text, Encoding.UTF8, "text/plain"));
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.Html, Encoding.UTF8, "text/html"));

            using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
            {
                EnableSsl = true, // STARTTLS on port 587: the password never travels as plain text
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(_options.SmtpUser, _options.SmtpPassword),
                Timeout = 15_000,
            };
            await client.SendMailAsync(mail, cancellationToken);
        }

        // "اسم المنصة <someone@gmail.com>" or just an address. Gmail always sends from the logged-in address,
        // so when the address in From is different, the SMTP user is used with the given name.
        private static MailAddress ParseFrom(string from, string smtpUser)
        {
            try
            {
                var parsed = new MailAddress(from);
                return string.Equals(parsed.Address, smtpUser, StringComparison.OrdinalIgnoreCase)
                    ? parsed
                    : new MailAddress(smtpUser, parsed.DisplayName);
            }
            catch (FormatException)
            {
                return new MailAddress(smtpUser);
            }
        }
    }
}
