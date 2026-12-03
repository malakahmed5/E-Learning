using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ELearningHub.Infrastructure.Data.Configurations
{
    public class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
    {
        public void Configure(EntityTypeBuilder<Expense> builder)
        {
            builder.Property(e => e.Title).HasMaxLength(150).IsRequired();
            builder.Property(e => e.Amount).HasPrecision(12, 2);
            builder.HasIndex(e => e.Date);
            builder.ToTable(t => t.HasCheckConstraint("ck_expenses_amount", "amount > 0"));
        }
    }
}
