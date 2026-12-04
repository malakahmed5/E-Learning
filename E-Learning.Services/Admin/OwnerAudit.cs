using ELearning.Services.Abstraction;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using System.Text.Json;

namespace ELearning.Services.Admin
{
    // Writes a row in the platform log for an action of the owner (registering a teacher, a new password, ...).
    // The owner's security page shows these rows. The caller saves.
    public class OwnerAudit
    {
        private readonly IHubDbContext _hub;
        private readonly ICurrentUser _currentUser;

        public OwnerAudit(IHubDbContext hub, ICurrentUser currentUser)
        {
            _hub = hub;
            _currentUser = currentUser;
        }

        public void Add(string action, string entityName, int entityId, object? details = null)
        {
            _hub.AuditLogs.Add(new HubAuditLog
            {
                AccountId = _currentUser.AccountId,
                Action = action,
                EntityName = entityName,
                EntityId = entityId.ToString(),
                // Never put a password or a code here.
                Details = details is null ? null : JsonSerializer.Serialize(details),
            });
        }
    }
}
