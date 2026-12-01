using ELearning.Infrastructure.Data.DbContexts;
using ELearning.Services.Messaging;
using ELearningHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ELearning.API.Messaging
{
    // Module 8 (docs/15: W6, W8): every 15 minutes, for every active teacher, sends the WhatsApp messages that do not
    // come from a click: missed homework (after the deadline) and the monthly report (on the teacher's month-end day).
    // Each event has a unique key, so running again never sends the same message twice.
    public class ParentMessagesJob : BackgroundService
    {
        private static readonly TimeSpan Every = TimeSpan.FromMinutes(15);

        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<ParentMessagesJob> _logger;

        public ParentMessagesJob(IServiceScopeFactory scopes, ILogger<ParentMessagesJob> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Let the application finish starting (and the databases finish updating) first.
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RunOnceAsync(_scopes, stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _logger.LogError(exception, "The parent messages job failed; it will try again.");
                }
                await Task.Delay(Every, stoppingToken);
            }
        }

        // Public so the tests can run one round on demand.
        public static async Task RunOnceAsync(IServiceScopeFactory scopes, CancellationToken cancellationToken = default)
        {
            using var scope = scopes.CreateScope();
            var hub = scope.ServiceProvider.GetRequiredService<HubDbContext>();
            var messenger = scope.ServiceProvider.GetRequiredService<ParentMessenger>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<ParentMessagesJob>>();
            var tenants = await hub.Tenants.AsNoTracking().Where(t => t.IsActive).Select(t => new { t.Id, t.DisplayName, t.ConnectionString }).ToListAsync(cancellationToken);
            foreach (var tenant in tenants)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await using var database = TenantDbContextFactory.Create(tenant.ConnectionString);
                    await messenger.RunScheduledAsync(database, hub, tenant.Id, tenant.DisplayName);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // One teacher's problem must not stop the others.
                    logger.LogError(exception, "Parent messages for teacher {TenantId} failed.", tenant.Id);
                }
            }
        }
    }
}
