using ELearning.Core.Entities.Students;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ELearning.Infrastructure.Data.Configurations.Students
{
    public class JoinRequestConfiguration : IEntityTypeConfiguration<JoinRequest>
    {
        public void Configure(EntityTypeBuilder<JoinRequest> builder)
        {
            builder.Property(r => r.FullName).HasMaxLength(150).IsRequired();
            builder.Property(r => r.PhoneNumber).HasMaxLength(15).IsRequired();
            builder.Property(r => r.Email).HasMaxLength(254).IsRequired();
            builder.Property(r => r.ParentName).HasMaxLength(150).IsRequired();
            builder.Property(r => r.ParentWhatsApp).HasMaxLength(15).IsRequired();

            builder.HasOne(r => r.PreferredGroup).WithMany().HasForeignKey(r => r.PreferredGroupId).OnDelete(DeleteBehavior.SetNull);

            // One waiting request per phone number.
            builder.HasIndex(r => r.PhoneNumber).IsUnique().HasFilter("status = 1");
            builder.HasIndex(r => new { r.Status, r.CreatedAt });
        }
    }
}
