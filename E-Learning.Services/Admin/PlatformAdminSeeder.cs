using ELearning.Services.Options;
using ELearning.Shared.Validation;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ELearning.Services.Admin
{
    // Creates the first platform admin when the platform has none.
    // Without it nobody could log in to register the first teacher.
    // The phone number and password come from configuration ("SeedAdmin"), never from code.
    public class PlatformAdminSeeder
    {
        private readonly IHubDbContext _hub;
        private readonly IPasswordHasher<Account> _passwordHasher;
        private readonly SeedAdminOptions _options;
        private readonly ILogger<PlatformAdminSeeder> _logger;

        public PlatformAdminSeeder(
            IHubDbContext hub,
            IPasswordHasher<Account> passwordHasher,
            IOptions<SeedAdminOptions> options,
            ILogger<PlatformAdminSeeder> logger)
        {
            _hub = hub;
            _passwordHasher = passwordHasher;
            _options = options.Value;
            _logger = logger;
        }

        public async Task SeedAsync()
        {
            var existingAdmin = await _hub.Accounts.FirstOrDefaultAsync(a => a.IsPlatformAdmin);
            if (existingAdmin is not null)
            {
                // Admins made before login codes were emailed have no email. Give the first one the configured email.
                if (existingAdmin.Email is null && !string.IsNullOrWhiteSpace(_options.Email))
                    existingAdmin.Email = ELearning.Services.Email.Mailer.Normalize(_options.Email);

                // Admins made before usernames existed get the configured one, when nobody else has it.
                if (existingAdmin.Username is null && LoginNames.TryNormalizeUsername(_options.Username, out var username)
                    && !await _hub.Accounts.AnyAsync(a => a.Username == username))
                    existingAdmin.Username = username;

                await _hub.SaveChangesAsync();
                return;
            }

            if (string.IsNullOrWhiteSpace(_options.Password)
                || !EgyptianPhone.TryNormalize(_options.PhoneNumber, out var phoneNumber))
            {
                _logger.LogWarning("There is no platform admin and the SeedAdmin settings are missing or not valid.");
                return;
            }

            var admin = new Account
            {
                FullName = string.IsNullOrWhiteSpace(_options.FullName) ? "Platform Admin" : _options.FullName,
                PhoneNumber = phoneNumber,
                IsPlatformAdmin = true,
                Username = LoginNames.TryNormalizeUsername(_options.Username, out var adminUsername) ? adminUsername : null,
                Email = string.IsNullOrWhiteSpace(_options.Email) ? null : ELearning.Services.Email.Mailer.Normalize(_options.Email),
            };
            admin.PasswordHash = _passwordHasher.HashPassword(admin, _options.Password);

            _hub.Accounts.Add(admin);
            await _hub.SaveChangesAsync();

            // The password is never written to the log.
            _logger.LogInformation("Created the first platform admin with phone number {PhoneNumber}", phoneNumber);
        }
    }
}
