using ELearning.Core.Entities.Exams;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ELearning.Infrastructure.Data.Configurations.Exams
{
    public class ExamConfiguration : IEntityTypeConfiguration<Exam>
    {
        public void Configure(EntityTypeBuilder<Exam> builder)
        {
            builder.Property(e => e.Title).HasMaxLength(150).IsRequired();
            builder.HasIndex(e => e.StartsAt);
            builder.HasOne(e => e.Paper).WithMany().HasForeignKey(e => e.PaperId).OnDelete(DeleteBehavior.SetNull);
            builder.ToTable(t =>
            {
                t.HasCheckConstraint("ck_exams_grade_level", "grade_level BETWEEN 1 AND 6");
                t.HasCheckConstraint("ck_exams_timing", "timing BETWEEN 1 AND 2");
                t.HasCheckConstraint("ck_exams_window", "ends_at > starts_at");
                t.HasCheckConstraint("ck_exams_duration", "duration_minutes BETWEEN 1 AND 600");
                t.HasCheckConstraint("ck_exams_attempts", "max_attempts BETWEEN 1 AND 10");
            });
        }
    }

    public class ChapterMaterialConfiguration : IEntityTypeConfiguration<ChapterMaterial>
    {
        public void Configure(EntityTypeBuilder<ChapterMaterial> builder)
        {
            builder.Property(m => m.FileName).HasMaxLength(200).IsRequired();
            builder.Property(m => m.Data).IsRequired();
            builder.HasOne(m => m.Chapter).WithMany().HasForeignKey(m => m.ChapterId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(m => m.ChapterId).IsUnique();
        }
    }

    public class ChatThreadConfiguration : IEntityTypeConfiguration<ChatThread>
    {
        public void Configure(EntityTypeBuilder<ChatThread> builder)
        {
            builder.Property(t => t.Title).HasMaxLength(200).IsRequired();
            builder.HasOne(t => t.Chapter).WithMany().HasForeignKey(t => t.ChapterId).OnDelete(DeleteBehavior.SetNull);
            builder.HasIndex(t => new { t.UserId, t.CreatedAt });
            builder.ToTable(t => t.HasCheckConstraint("ck_chat_threads_kind", "kind BETWEEN 1 AND 3"));
        }
    }

    public class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
    {
        public void Configure(EntityTypeBuilder<ChatMessage> builder)
        {
            builder.Property(m => m.Text).HasMaxLength(8000).IsRequired();
            builder.HasOne(m => m.Thread).WithMany(t => t.Messages).HasForeignKey(m => m.ThreadId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(m => new { m.ThreadId, m.CreatedAt });
        }
    }

    public class ParentMessageConfiguration : IEntityTypeConfiguration<ELearning.Core.Entities.Tracking.ParentMessage>
    {
        public void Configure(EntityTypeBuilder<ELearning.Core.Entities.Tracking.ParentMessage> builder)
        {
            builder.Property(m => m.ToNumber).HasMaxLength(20).IsRequired();
            builder.Property(m => m.Text).HasMaxLength(2000).IsRequired();
            builder.Property(m => m.Error).HasMaxLength(500);
            builder.Property(m => m.EventKey).HasMaxLength(100).IsRequired();
            // One message per event, even when two requests handle it at the same moment.
            builder.HasIndex(m => m.EventKey).IsUnique();
            builder.HasIndex(m => m.CreatedAt);
            builder.HasOne(m => m.Student).WithMany().HasForeignKey(m => m.StudentId).OnDelete(DeleteBehavior.Cascade);
            builder.ToTable(t =>
            {
                t.HasCheckConstraint("ck_parent_messages_kind", "kind BETWEEN 1 AND 4");
                t.HasCheckConstraint("ck_parent_messages_status", "status BETWEEN 1 AND 4");
            });
        }
    }

    public class ExamPaperConfiguration : IEntityTypeConfiguration<ExamPaper>
    {
        public void Configure(EntityTypeBuilder<ExamPaper> builder)
        {
            builder.Property(p => p.FileName).HasMaxLength(200).IsRequired();
            builder.Property(p => p.Data).IsRequired();
        }
    }

    public class ExamQuestionConfiguration : IEntityTypeConfiguration<ExamQuestion>
    {
        public void Configure(EntityTypeBuilder<ExamQuestion> builder)
        {
            builder.HasOne(q => q.Exam).WithMany(e => e.Questions).HasForeignKey(q => q.ExamId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(q => q.Question).WithMany().HasForeignKey(q => q.QuestionId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(q => new { q.ExamId, q.QuestionId }).IsUnique();
            builder.ToTable(t => t.HasCheckConstraint("ck_exam_questions_points", "points BETWEEN 1 AND 100"));
        }
    }

    public class ExamRuleConfiguration : IEntityTypeConfiguration<ExamRule>
    {
        public void Configure(EntityTypeBuilder<ExamRule> builder)
        {
            builder.HasOne(r => r.Exam).WithMany(e => e.Rules).HasForeignKey(r => r.ExamId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(r => r.Chapter).WithMany().HasForeignKey(r => r.ChapterId).OnDelete(DeleteBehavior.Restrict);
            builder.ToTable(t =>
            {
                t.HasCheckConstraint("ck_exam_rules_count", "count BETWEEN 1 AND 50");
                t.HasCheckConstraint("ck_exam_rules_points", "points_each BETWEEN 1 AND 100");
                t.HasCheckConstraint("ck_exam_rules_difficulty", "difficulty BETWEEN 1 AND 3");
            });
        }
    }

    public class ExamGroupConfiguration : IEntityTypeConfiguration<ExamGroup>
    {
        public void Configure(EntityTypeBuilder<ExamGroup> builder)
        {
            builder.HasOne(g => g.Exam).WithMany(e => e.Groups).HasForeignKey(g => g.ExamId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(g => g.Group).WithMany().HasForeignKey(g => g.GroupId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(g => new { g.ExamId, g.GroupId }).IsUnique();
        }
    }

    public class ExamAttemptConfiguration : IEntityTypeConfiguration<ExamAttempt>
    {
        public void Configure(EntityTypeBuilder<ExamAttempt> builder)
        {
            builder.Property(a => a.Score).HasPrecision(6, 2);
            builder.HasOne(a => a.Exam).WithMany(e => e.Attempts).HasForeignKey(a => a.ExamId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(a => a.Student).WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
            // Two starts at the same moment (two tabs) cannot both be attempt number 1.
            builder.HasIndex(a => new { a.ExamId, a.StudentId, a.AttemptNumber }).IsUnique();
            builder.ToTable(t => t.HasCheckConstraint("ck_exam_attempts_status", "status BETWEEN 1 AND 3"));
        }
    }

    public class ExamAttemptQuestionConfiguration : IEntityTypeConfiguration<ExamAttemptQuestion>
    {
        public void Configure(EntityTypeBuilder<ExamAttemptQuestion> builder)
        {
            builder.Property(q => q.ChoiceOrder).HasMaxLength(50);
            builder.Property(q => q.Text).HasMaxLength(4000);
            builder.Property(q => q.AwardedPoints).HasPrecision(6, 2);
            builder.Property(q => q.AiPoints).HasPrecision(6, 2);
            builder.Property(q => q.AiReason).HasMaxLength(2000);
            builder.HasOne(q => q.Attempt).WithMany(a => a.Questions).HasForeignKey(q => q.AttemptId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(q => q.Question).WithMany().HasForeignKey(q => q.QuestionId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(q => q.Photo).WithMany().HasForeignKey(q => q.PhotoId).OnDelete(DeleteBehavior.SetNull);
            builder.HasIndex(q => new { q.AttemptId, q.QuestionId }).IsUnique();
        }
    }

    public class ExamPageEventConfiguration : IEntityTypeConfiguration<ExamPageEvent>
    {
        public void Configure(EntityTypeBuilder<ExamPageEvent> builder)
        {
            builder.HasOne(e => e.Attempt).WithMany(a => a.PageEvents).HasForeignKey(e => e.AttemptId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(e => e.AttemptId);
        }
    }
}
