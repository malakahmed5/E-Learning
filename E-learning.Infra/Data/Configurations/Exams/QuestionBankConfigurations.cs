using ELearning.Core.Entities.Exams;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ELearning.Infrastructure.Data.Configurations.Exams
{
    public class ChapterConfiguration : IEntityTypeConfiguration<Chapter>
    {
        public void Configure(EntityTypeBuilder<Chapter> builder)
        {
            builder.Property(c => c.Name).HasMaxLength(150).IsRequired();

            // Two chapters of the same year cannot share a name while both are in use.
            builder.HasIndex(c => new { c.GradeLevel, c.Name }).IsUnique().HasFilter("is_archived = false");
            builder.HasIndex(c => new { c.GradeLevel, c.SortOrder });

            builder.ToTable(t => t.HasCheckConstraint("ck_chapters_grade_level", "grade_level BETWEEN 1 AND 6"));
        }
    }

    public class TopicConfiguration : IEntityTypeConfiguration<Topic>
    {
        public void Configure(EntityTypeBuilder<Topic> builder)
        {
            builder.Property(t => t.Name).HasMaxLength(150).IsRequired();
            builder.HasOne(t => t.Chapter).WithMany(c => c.Topics).HasForeignKey(t => t.ChapterId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(t => new { t.ChapterId, t.Name }).IsUnique().HasFilter("is_archived = false");
        }
    }

    public class TeacherSettingsWhatsAppConfiguration : IEntityTypeConfiguration<ELearning.Core.Entities.Settings.TeacherSettings>
    {
        public void Configure(EntityTypeBuilder<ELearning.Core.Entities.Settings.TeacherSettings> builder)
        {
            builder.Property(s => s.WhatsAppNumber).HasMaxLength(20);
            builder.ToTable(t => t.HasCheckConstraint("ck_teacher_settings_report_day", "report_day BETWEEN 0 AND 28"));
        }
    }

    public class QuestionConfiguration : IEntityTypeConfiguration<Question>
    {
        public void Configure(EntityTypeBuilder<Question> builder)
        {
            builder.Property(q => q.Text).HasMaxLength(4000).IsRequired();
            builder.Property(q => q.ModelAnswer).HasMaxLength(4000);

            builder.HasOne(q => q.Chapter).WithMany().HasForeignKey(q => q.ChapterId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(q => q.Topic).WithMany().HasForeignKey(q => q.TopicId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(q => q.Image).WithMany().HasForeignKey(q => q.ImageId).OnDelete(DeleteBehavior.SetNull);

            // The bank is filtered by year, chapter, topic, type and difficulty.
            builder.HasIndex(q => new { q.GradeLevel, q.ChapterId, q.TopicId });
            builder.HasIndex(q => new { q.ChapterId, q.Difficulty });

            builder.ToTable(t =>
            {
                t.HasCheckConstraint("ck_questions_grade_level", "grade_level BETWEEN 1 AND 6");
                t.HasCheckConstraint("ck_questions_type", "type BETWEEN 1 AND 4");
                t.HasCheckConstraint("ck_questions_difficulty", "difficulty BETWEEN 1 AND 3");
                t.HasCheckConstraint("ck_questions_points", "points BETWEEN 1 AND 100");
                // A true/false question always has its answer; other types never do.
                t.HasCheckConstraint("ck_questions_true_false_answer", "(type = 2) = (correct_answer IS NOT NULL)");
                // Bank questions always have a chapter; only answer-sheet boxes of a PDF exam have none.
                t.HasCheckConstraint("ck_questions_chapter", "is_answer_sheet OR chapter_id IS NOT NULL");
            });
        }
    }

    public class QuestionChoiceConfiguration : IEntityTypeConfiguration<QuestionChoice>
    {
        public void Configure(EntityTypeBuilder<QuestionChoice> builder)
        {
            builder.Property(c => c.Text).HasMaxLength(1000).IsRequired();
            builder.HasOne(c => c.Question).WithMany(q => q.Choices).HasForeignKey(c => c.QuestionId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(c => new { c.QuestionId, c.SortOrder }).IsUnique();
        }
    }

    public class QuestionImageConfiguration : IEntityTypeConfiguration<QuestionImage>
    {
        public void Configure(EntityTypeBuilder<QuestionImage> builder)
        {
            builder.Property(i => i.ContentType).HasMaxLength(50).IsRequired();
            builder.Property(i => i.Data).IsRequired();
        }
    }
}
