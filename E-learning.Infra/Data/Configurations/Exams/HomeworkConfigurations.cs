using ELearning.Core.Entities.Exams;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ELearning.Infrastructure.Data.Configurations.Exams
{
    public class HomeworkConfiguration : IEntityTypeConfiguration<Homework>
    {
        public void Configure(EntityTypeBuilder<Homework> builder)
        {
            builder.Property(h => h.Title).HasMaxLength(150).IsRequired();
            builder.ToTable(t =>
            {
                t.HasCheckConstraint("ck_homeworks_grade_level", "grade_level BETWEEN 1 AND 6");
                t.HasCheckConstraint("ck_homeworks_close_hours", "close_hours_before BETWEEN 0 AND 72");
                t.HasCheckConstraint("ck_homeworks_quiz", "quiz_question_count BETWEEN 0 AND 30 AND quiz_pass_percent BETWEEN 0 AND 100 AND quiz_max_attempts BETWEEN 1 AND 10");
            });
        }
    }

    public class HomeworkQuestionConfiguration : IEntityTypeConfiguration<HomeworkQuestion>
    {
        public void Configure(EntityTypeBuilder<HomeworkQuestion> builder)
        {
            builder.HasOne(q => q.Homework).WithMany(h => h.Questions).HasForeignKey(q => q.HomeworkId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(q => q.Question).WithMany().HasForeignKey(q => q.QuestionId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(q => new { q.HomeworkId, q.QuestionId }).IsUnique();
            builder.ToTable(t => t.HasCheckConstraint("ck_homework_questions_points", "points BETWEEN 1 AND 100"));
        }
    }

    public class HomeworkTargetConfiguration : IEntityTypeConfiguration<HomeworkTarget>
    {
        public void Configure(EntityTypeBuilder<HomeworkTarget> builder)
        {
            builder.HasOne(t => t.Homework).WithMany(h => h.Targets).HasForeignKey(t => t.HomeworkId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(t => t.Group).WithMany().HasForeignKey(t => t.GroupId).OnDelete(DeleteBehavior.Restrict);

            // One homework per lesson of a group. This index also stops two people giving the same lesson two homeworks.
            builder.HasIndex(t => new { t.GroupId, t.LessonDate }).IsUnique();
            builder.ToTable(t => t.HasCheckConstraint("ck_homework_targets_window", "closes_at > opens_at"));
        }
    }

    public class HomeworkSubmissionConfiguration : IEntityTypeConfiguration<HomeworkSubmission>
    {
        public void Configure(EntityTypeBuilder<HomeworkSubmission> builder)
        {
            builder.Property(s => s.Score).HasPrecision(6, 2);
            builder.HasOne(s => s.Target).WithMany(t => t.Submissions).HasForeignKey(s => s.TargetId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(s => s.Student).WithMany().HasForeignKey(s => s.StudentId).OnDelete(DeleteBehavior.Restrict);

            // One hand-in per student and lesson.
            builder.HasIndex(s => new { s.TargetId, s.StudentId }).IsUnique();
            builder.HasIndex(s => s.StudentId);
            builder.ToTable(t => t.HasCheckConstraint("ck_homework_submissions_status", "status BETWEEN 1 AND 3"));
        }
    }

    public class HomeworkAnswerConfiguration : IEntityTypeConfiguration<HomeworkAnswer>
    {
        public void Configure(EntityTypeBuilder<HomeworkAnswer> builder)
        {
            builder.Property(a => a.Text).HasMaxLength(4000);
            builder.Property(a => a.AwardedPoints).HasPrecision(6, 2);
            builder.Property(a => a.AiPoints).HasPrecision(6, 2);
            builder.Property(a => a.AiReason).HasMaxLength(2000);
            builder.HasOne(a => a.Submission).WithMany(s => s.Answers).HasForeignKey(a => a.SubmissionId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(a => a.Question).WithMany().HasForeignKey(a => a.QuestionId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(a => a.Photo).WithMany().HasForeignKey(a => a.PhotoId).OnDelete(DeleteBehavior.SetNull);

            // One answer per question; this also settles two saves of the same answer at once.
            builder.HasIndex(a => new { a.SubmissionId, a.QuestionId }).IsUnique();
        }
    }

    public class AnswerPhotoConfiguration : IEntityTypeConfiguration<AnswerPhoto>
    {
        public void Configure(EntityTypeBuilder<AnswerPhoto> builder)
        {
            builder.Property(p => p.ContentType).HasMaxLength(50).IsRequired();
            builder.Property(p => p.Data).IsRequired();
            builder.HasIndex(p => p.StudentId);
        }
    }

    public class HomeworkExtensionConfiguration : IEntityTypeConfiguration<HomeworkExtension>
    {
        public void Configure(EntityTypeBuilder<HomeworkExtension> builder)
        {
            builder.HasOne(e => e.Target).WithMany().HasForeignKey(e => e.TargetId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(e => e.Student).WithMany().HasForeignKey(e => e.StudentId).OnDelete(DeleteBehavior.Restrict);
            // One new deadline per student and lesson (reopening again moves it).
            builder.HasIndex(e => new { e.TargetId, e.StudentId }).IsUnique();
        }
    }

    public class QuizAttemptConfiguration : IEntityTypeConfiguration<QuizAttempt>
    {
        public void Configure(EntityTypeBuilder<QuizAttempt> builder)
        {
            builder.HasOne(a => a.Submission).WithMany(s => s.QuizAttempts).HasForeignKey(a => a.SubmissionId).OnDelete(DeleteBehavior.Cascade);
            // Two quizzes started at the same moment cannot both be try number 2.
            builder.HasIndex(a => new { a.SubmissionId, a.AttemptNumber }).IsUnique();
        }
    }

    public class QuizAttemptQuestionConfiguration : IEntityTypeConfiguration<QuizAttemptQuestion>
    {
        public void Configure(EntityTypeBuilder<QuizAttemptQuestion> builder)
        {
            builder.HasOne(q => q.Attempt).WithMany(a => a.Questions).HasForeignKey(q => q.AttemptId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(q => q.Question).WithMany().HasForeignKey(q => q.QuestionId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(q => new { q.AttemptId, q.QuestionId }).IsUnique();
        }
    }
}
