namespace ELearning.Core.Contracts
{
    // One email to one person. Html is what most mail apps show; Text is for the rest.
    public sealed record EmailMessage(string To, string Subject, string Html, string Text);

    // Sends emails. The real one uses the Resend service; without an API key the emails are
    // saved as files instead, so the platform still works on a developer's machine.
    public interface IEmailSender
    {
        // Throws when the email could not be handed to the provider.
        Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
    }
}
