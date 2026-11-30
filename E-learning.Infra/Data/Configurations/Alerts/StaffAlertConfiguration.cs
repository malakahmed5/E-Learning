using ELearning.Core.Entities.Alerts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ELearning.Infrastructure.Data.Configurations.Alerts
{
    public class StaffAlertConfiguration : IEntityTypeConfiguration<StaffAlert>
    {
        public void Configure(EntityTypeBuilder<StaffAlert> builder)
        {
            builder.HasOne(a => a.Student).WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(a => a.ResolvedBy).WithMany().HasForeignKey(a => a.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);

            // The bell asks "open alerts, newest first" on every page.
            builder.HasIndex(a => new { a.ResolvedAt, a.CreatedAt });
        }
    }
}
