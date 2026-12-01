using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ELearningHub.Infrastructure.Data.Configurations
{
    public class AiPlanConfiguration : IEntityTypeConfiguration<AiPlan>
    {
        public void Configure(EntityTypeBuilder<AiPlan> builder)
        {
            builder.Property(p => p.Name).HasMaxLength(80).IsRequired();
            builder.Property(p => p.Price).HasPrecision(10, 2);
            builder.ToTable(t =>
            {
                t.HasCheckConstraint("ck_ai_plans_price", "price >= 0");
                t.HasCheckConstraint("ck_ai_plans_amounts", "questions_per_month >= 0 AND gradings_per_month >= 0");
            });
        }
    }

    public class AiSubscriptionConfiguration : IEntityTypeConfiguration<AiSubscription>
    {
        public void Configure(EntityTypeBuilder<AiSubscription> builder)
        {
            builder.Property(s => s.PlanName).HasMaxLength(80).IsRequired();
            builder.Property(s => s.Price).HasPrecision(10, 2);
            builder.Property(s => s.Note).HasMaxLength(200);
            builder.HasOne(s => s.Tenant).WithMany().HasForeignKey(s => s.TenantId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(s => s.Plan).WithMany().HasForeignKey(s => s.PlanId).OnDelete(DeleteBehavior.SetNull);
            builder.HasOne(s => s.ActivatedByAccount).WithMany().HasForeignKey(s => s.ActivatedByAccountId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(s => new { s.TenantId, s.EndsAt });
            builder.ToTable(t =>
            {
                t.HasCheckConstraint("ck_ai_subscriptions_period", "ends_at > starts_at");
                // The guarded update keeps these true; the database refuses anything else.
                t.HasCheckConstraint("ck_ai_subscriptions_questions", "questions_used >= 0 AND questions_used <= questions_limit");
                t.HasCheckConstraint("ck_ai_subscriptions_gradings", "gradings_used >= 0 AND gradings_used <= gradings_limit");
            });
        }
    }

    public class MessagePlanConfiguration : IEntityTypeConfiguration<MessagePlan>
    {
        public void Configure(EntityTypeBuilder<MessagePlan> builder)
        {
            builder.Property(p => p.Name).HasMaxLength(80).IsRequired();
            builder.Property(p => p.Price).HasPrecision(10, 2);
            builder.ToTable(t =>
            {
                t.HasCheckConstraint("ck_message_plans_price", "price >= 0");
                t.HasCheckConstraint("ck_message_plans_amount", "messages_per_month >= 0");
            });
        }
    }

    public class MessageSubscriptionConfiguration : IEntityTypeConfiguration<MessageSubscription>
    {
        public void Configure(EntityTypeBuilder<MessageSubscription> builder)
        {
            builder.Property(s => s.PlanName).HasMaxLength(80).IsRequired();
            builder.Property(s => s.Price).HasPrecision(10, 2);
            builder.Property(s => s.Note).HasMaxLength(200);
            builder.HasOne(s => s.Tenant).WithMany().HasForeignKey(s => s.TenantId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(s => s.Plan).WithMany().HasForeignKey(s => s.PlanId).OnDelete(DeleteBehavior.SetNull);
            builder.HasOne(s => s.ActivatedByAccount).WithMany().HasForeignKey(s => s.ActivatedByAccountId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(s => new { s.TenantId, s.EndsAt });
            builder.ToTable(t =>
            {
                t.HasCheckConstraint("ck_message_subscriptions_period", "ends_at > starts_at");
                t.HasCheckConstraint("ck_message_subscriptions_used", "messages_used >= 0 AND messages_used <= messages_limit");
            });
        }
    }

    public class AiUsageConfiguration : IEntityTypeConfiguration<AiUsage>
    {
        public void Configure(EntityTypeBuilder<AiUsage> builder)
        {
            builder.HasOne(u => u.Subscription).WithMany().HasForeignKey(u => u.SubscriptionId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(u => u.Account).WithMany().HasForeignKey(u => u.AccountId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(u => new { u.TenantId, u.CreatedAt });
            builder.ToTable(t => t.HasCheckConstraint("ck_ai_usages_units", "units > 0"));
        }
    }
}
