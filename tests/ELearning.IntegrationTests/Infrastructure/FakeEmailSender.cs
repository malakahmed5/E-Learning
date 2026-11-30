using ELearning.Core.Contracts;
using System.Text.RegularExpressions;

namespace ELearning.IntegrationTests.Infrastructure
{
    // Stands in for the email provider: keeps every email in memory so tests can read the codes.
    public class FakeEmailSender : IEmailSender
    {
        private readonly List<EmailMessage> _sent = [];

        // Set to true to make every send fail, like a provider that is down.
        public bool FailAll { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            if (FailAll)
                throw new InvalidOperationException("The fake email provider is set to fail.");

            lock (_sent)
                _sent.Add(message);
            return Task.CompletedTask;
        }

        public List<EmailMessage> SentTo(string email)
        {
            lock (_sent)
                return _sent.Where(m => string.Equals(m.To, email, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        // The 6-digit login code in the newest login email to this address.
        public string LatestLoginCode(string email)
        {
            var message = SentTo(email).Last(m => m.Subject.StartsWith("كود الدخول"));
            return Regex.Match(message.Text, @"\b\d{6}\b").Value;
        }

        // The "XXXX-XXXX-XXXX" code in the newest invite, password reset or subscription email to this address.
        public string LatestLongCode(string email)
        {
            var message = SentTo(email).Last(m => !m.Subject.StartsWith("كود الدخول"));
            return Regex.Match(message.Text, @"[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}").Value;
        }
    }
}
