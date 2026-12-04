namespace ELearning.Infrastructure.Email
{
    // Section "Email" of the configuration. The API key is a secret: keep it in
    // appsettings.Development.json (not in git) or in an environment variable, never in the website.
    public class EmailOptions
    {
        // "Smtp" (for example Gmail) or "Resend" send real emails.
        // "File" saves each email as a file in OutboxFolder (for development).
        public string Provider { get; set; } = "File";

        public string? ResendApiKey { get; set; }

        // For Provider = Smtp. Gmail: smtp.gmail.com, port 587, the Gmail address, and a Google App Password.
        public string SmtpHost { get; set; } = "smtp.gmail.com";
        public int SmtpPort { get; set; } = 587;
        public string? SmtpUser { get; set; }
        public string? SmtpPassword { get; set; }

        // The sender, for example "منصة المدرس <no-reply@your-domain.com>". The domain must be verified in Resend.
        public string From { get; set; } = "E-Learning <onboarding@resend.dev>";

        public string OutboxFolder { get; set; } = "email-outbox";
    }
}
