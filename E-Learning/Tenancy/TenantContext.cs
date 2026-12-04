using ELearning.Core.Contracts;

namespace ELearning.API.Tenancy
{
    // The teacher of the current request. Filled once per request by TenantResolutionMiddleware.
    public class TenantContext : ITenantProvider
    {
        public int? TenantId { get; private set; }
        public string? Slug { get; private set; }
        public string? ConnectionString { get; private set; }

        // What this user may do at this teacher. Teachers and students: everything their role allows.
        public ELearning.Shared.Security.AssistantPermission Permissions { get; private set; } = ELearning.Shared.Security.AssistantPermission.All;

        public void Set(TenantInfo tenant)
        {
            TenantId = tenant.Id;
            Slug = tenant.Slug;
            ConnectionString = tenant.ConnectionString;
        }

        public void SetPermissions(ELearning.Shared.Security.AssistantPermission permissions)
        {
            Permissions = permissions;
        }
    }

    public record TenantInfo(int Id, string Slug, string ConnectionString);
}
