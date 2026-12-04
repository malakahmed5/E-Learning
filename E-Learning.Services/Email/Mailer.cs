using ELearning.Core.Contracts;
using Microsoft.Extensions.Logging;

namespace ELearning.Services.Email
{
    // Sends an email and reports success instead of throwing,
    // so each caller decides what a failed email means for its own request.
    public class Mailer
    {
        private readonly IEmailSender _sender;
        private readonly ILogger<Mailer> _logger;

        public Mailer(IEmailSender sender, ILogger<Mailer> logger)
        {
            _sender = sender;
            _logger = logger;
        }

        public async Task<bool> TrySendAsync(EmailMessage message)
        {
            try
            {
                await _sender.SendAsync(message);
                return true;
            }
            catch (Exception exception)
            {
                // The address is masked and the code is never logged.
                _logger.LogError(exception, "Sending the email \"{Subject}\" to {To} failed", message.Subject, MaskEmail(message.To));
                return false;
            }
        }

        // "mona.ahmed@gmail.com" -> "mo***@gmail.com". Shown on screen to say where a code went.
        public static string MaskEmail(string email)
        {
            var at = email.IndexOf('@');
            if (at <= 0)
                return "***";

            var visible = Math.Min(2, at);
            return email[..visible] + "***" + email[at..];
        }

        // Emails are compared and stored in lower case, without spaces.
        public static string Normalize(string email)
        {
            return email.Trim().ToLowerInvariant();
        }
    }
}
