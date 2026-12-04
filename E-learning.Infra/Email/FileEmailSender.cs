using ELearning.Core.Contracts;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace ELearning.Infrastructure.Email
{
    // Development only: instead of sending, saves each email as two files in the outbox folder:
    //   <time>-<to>.html  open it in a browser to see the email,
    //   <time>-<to>.json  read by the browser tests to get the code.
    public class FileEmailSender : IEmailSender
    {
        private static readonly object WriteLock = new();
        private readonly EmailOptions _options;

        public FileEmailSender(IOptions<EmailOptions> options)
        {
            _options = options.Value;
        }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            var folder = Path.GetFullPath(_options.OutboxFolder);
            Directory.CreateDirectory(folder);

            var safeTo = string.Concat(message.To.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' or '@' ? c : '_'));
            lock (WriteLock)
            {
                var name = $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fffffff}-{safeTo}";
                File.WriteAllText(Path.Combine(folder, name + ".html"), message.Html);
                File.WriteAllText(Path.Combine(folder, name + ".json"), JsonSerializer.Serialize(message));
            }
            return Task.CompletedTask;
        }
    }
}
