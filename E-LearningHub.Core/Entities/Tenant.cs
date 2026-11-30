namespace ELearningHub.Core.Entities
{
    // One teacher. Each teacher has a separate E-Learning database; this row says where it is.
    public class Tenant : HubEntity
    {
        public string Slug { get; set; } = default!;
        public string DisplayName { get; set; } = default!;
        public string? LogoUrl { get; set; }

        // The teacher's public profile on their own link (decision D1.4).
        public string? PhotoUrl { get; set; }
        public string? Subject { get; set; }
        public string? Bio { get; set; }

        // The teacher's own domain (for example mr-ahmed.com), set by the owner. Lower case, unique.
        // It still needs the domain's DNS to point at the platform's server.
        public string? CustomDomain { get; set; }
        public bool IsActive { get; set; } = true;

        // Connection string of this teacher's own database.
        public string ConnectionString { get; set; } = default!;

        public ICollection<Membership> Memberships { get; set; } = [];
    }
}
