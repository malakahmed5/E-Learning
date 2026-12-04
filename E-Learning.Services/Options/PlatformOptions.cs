namespace ELearning.Services.Options
{
    // Section "Platform" of the configuration.
    public class PlatformOptions
    {
        // What a student pays the platform for 30 days, in Egyptian pounds (features document: 50 EGP).
        // Used for the expected income on the owner's dashboard.
        public decimal StudentMonthlyFee { get; set; } = 50;
    }
}
