using ELearning.Core.Entities.Tracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ELearning.Infrastructure.Data.Configurations.Tracking
{
    public class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
    {
        public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
        {
            builder.HasOne(a => a.Student).WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(a => a.Group).WithMany().HasForeignKey(a => a.GroupId).OnDelete(DeleteBehavior.Restrict);

            // One mark per student and date. This index also decides the winner when two people click at once.
            builder.HasIndex(a => new { a.StudentId, a.LessonDate }).IsUnique();
            builder.HasIndex(a => new { a.GroupId, a.LessonDate });

            builder.ToTable(t => t.HasCheckConstraint("ck_attendance_records_status", "status BETWEEN 1 AND 4"));
        }
    }

    public class MonthlyPaymentConfiguration : IEntityTypeConfiguration<MonthlyPayment>
    {
        public void Configure(EntityTypeBuilder<MonthlyPayment> builder)
        {
            builder.HasOne(p => p.Student).WithMany().HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(p => new { p.StudentId, p.Month }).IsUnique();
            builder.HasIndex(p => p.Month);

            builder.ToTable(t => t.HasCheckConstraint("ck_monthly_payments_first_day", "EXTRACT(DAY FROM month) = 1"));
        }
    }

    public class LessonPaymentConfiguration : IEntityTypeConfiguration<LessonPayment>
    {
        public void Configure(EntityTypeBuilder<LessonPayment> builder)
        {
            builder.HasOne(p => p.Student).WithMany().HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(p => new { p.StudentId, p.LessonDate }).IsUnique();
        }
    }

    public class TrackingColumnConfiguration : IEntityTypeConfiguration<TrackingColumn>
    {
        public void Configure(EntityTypeBuilder<TrackingColumn> builder)
        {
            builder.Property(c => c.Name).HasMaxLength(100).IsRequired();

            // Names are unique among the columns in use. An archived column frees its name.
            builder.HasIndex(c => c.Name).IsUnique().HasFilter("is_archived = false");

            builder.ToTable(t => t.HasCheckConstraint("ck_tracking_columns_grade_level", "grade_level IS NULL OR grade_level BETWEEN 1 AND 6"));
        }
    }

    public class TrackingMarkConfiguration : IEntityTypeConfiguration<TrackingMark>
    {
        public void Configure(EntityTypeBuilder<TrackingMark> builder)
        {
            builder.HasOne(m => m.Column).WithMany(c => c.Marks).HasForeignKey(m => m.ColumnId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(m => m.Student).WithMany().HasForeignKey(m => m.StudentId).OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(m => new { m.ColumnId, m.StudentId }).IsUnique();
        }
    }
}
