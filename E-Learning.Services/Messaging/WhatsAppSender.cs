using System.Collections.Concurrent;

namespace ELearning.Services.Messaging
{
    // Module 8 (docs/15: W1): the WhatsApp sending service is chosen later. Until then the fake one keeps every
    // message in memory (and in the teacher's message log) instead of sending it, so everything can be tried.
    public class WhatsAppOptions
    {
        // "Fake" until the owner chooses a service (Meta WhatsApp Cloud API, Twilio...).
        public string Provider { get; set; } = "Fake";
    }

    public sealed record WhatsAppResult(bool Sent, string? Error);

    public interface IWhatsAppSender
    {
        // W2: from the teacher's own number.
        Task<WhatsAppResult> SendAsync(string fromNumber, string toNumber, string text, CancellationToken cancellationToken);
    }

    public class FakeWhatsAppSender : IWhatsAppSender
    {
        // What was "sent", newest last (tests and the developer can read it).
        public ConcurrentQueue<(string From, string To, string Text)> Outbox { get; } = new();

        public Task<WhatsAppResult> SendAsync(string fromNumber, string toNumber, string text, CancellationToken cancellationToken)
        {
            // A number ending in 0000 is refused, so a failed send can be tried out.
            if (toNumber.EndsWith("0000", StringComparison.Ordinal))
                return Task.FromResult(new WhatsAppResult(false, "Fake failure."));
            Outbox.Enqueue((fromNumber, toNumber, text));
            return Task.FromResult(new WhatsAppResult(true, null));
        }
    }
}
