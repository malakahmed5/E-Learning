using ELearning.Core.Entities.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ELearning.Infrastructure.Data.Configurations
{
    public class TeacherSettingsConfiguration : IEntityTypeConfiguration<TeacherSettings>
    {
        public void Configure(EntityTypeBuilder<TeacherSettings> builder)
        {
            // Always one row with Id 1, written by the code (not numbered by the database).
            builder.Property(s => s.Id).ValueGeneratedNever();
            builder.ToTable(t => t.HasCheckConstraint("ck_teacher_settings_single_row", "id = 1"));
        }
    }
}
