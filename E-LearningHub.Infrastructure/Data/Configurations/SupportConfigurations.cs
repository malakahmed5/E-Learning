using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ELearningHub.Infrastructure.Data.Configurations
{
    public class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
    {
        public void Configure(EntityTypeBuilder<SupportTicket> builder)
        {
            builder.Property(t => t.Subject).HasMaxLength(150).IsRequired();
            builder.HasOne(t => t.Tenant).WithMany().HasForeignKey(t => t.TenantId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(t => t.OpenedByAccount).WithMany().HasForeignKey(t => t.OpenedByAccountId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(t => new { t.TenantId, t.Target, t.IsClosed });
            builder.HasIndex(t => new { t.Target, t.IsClosed, t.LastMessageAt });
        }
    }

    public class SupportMessageConfiguration : IEntityTypeConfiguration<SupportMessage>
    {
        public void Configure(EntityTypeBuilder<SupportMessage> builder)
        {
            builder.Property(m => m.Text).HasMaxLength(2000).IsRequired();
            builder.HasOne(m => m.Ticket).WithMany(t => t.Messages).HasForeignKey(m => m.TicketId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(m => m.AuthorAccount).WithMany().HasForeignKey(m => m.AuthorAccountId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
