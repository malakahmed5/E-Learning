namespace ELearningHub.Core.Entities
{
    public enum TenantImageKind
    {
        Logo = 1,
        Photo = 2,
    }

    // A teacher's logo or photo. Kept in the hub (small files, at most 1 MB), served by a public endpoint.
    public class TenantImage
    {
        public int TenantId { get; set; }
        public Tenant Tenant { get; set; } = default!;

        public TenantImageKind Kind { get; set; }
        public string ContentType { get; set; } = default!;
        public byte[] Data { get; set; } = [];
        public DateTime UpdatedAt { get; set; }
    }
}
