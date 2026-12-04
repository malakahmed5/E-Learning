using ELearning.Core.Contracts;
using ELearning.Core.Entities;
using ELearning.Core.Entities.Alerts;
using ELearning.Core.Entities.Auditing;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Groups;
using ELearning.Core.Entities.Identity;
using ELearning.Core.Entities.Students;
using ELearning.Core.Entities.Settings;
using ELearning.Core.Entities.Subscriptions;
using ELearning.Core.Entities.Tracking;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace ELearning.Infrastructure.Data.DbContexts
{
    // One teacher's database. Which database it points at is decided per request,
    // from the teacher's connection string stored in the hub.
    public class ELearningDbContext : DbContext, IELearningDbContext
    {
        public ELearningDbContext(DbContextOptions<ELearningDbContext> options) : base(options) { }

        #region DbSets
        public DbSet<User> Users => Set<User>();

        public DbSet<Center> Centers => Set<Center>();
        public DbSet<Group> Groups => Set<Group>();
        public DbSet<GroupSchedule> GroupSchedules => Set<GroupSchedule>();

        public DbSet<Student> Students => Set<Student>();
        public DbSet<SubscriptionPeriod> SubscriptionPeriods => Set<SubscriptionPeriod>();
        public DbSet<JoinRequest> JoinRequests => Set<JoinRequest>();

        public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
        public DbSet<MonthlyPayment> MonthlyPayments => Set<MonthlyPayment>();
        public DbSet<LessonPayment> LessonPayments => Set<LessonPayment>();
        public DbSet<TeacherSettings> TeacherSettings => Set<TeacherSettings>();
        public DbSet<TrackingColumn> TrackingColumns => Set<TrackingColumn>();
        public DbSet<TrackingMark> TrackingMarks => Set<TrackingMark>();

        public DbSet<StaffAlert> StaffAlerts => Set<StaffAlert>();

        public DbSet<Chapter> Chapters => Set<Chapter>();
        public DbSet<Topic> Topics => Set<Topic>();
        public DbSet<Question> Questions => Set<Question>();
        public DbSet<QuestionChoice> QuestionChoices => Set<QuestionChoice>();
        public DbSet<QuestionImage> QuestionImages => Set<QuestionImage>();

        public DbSet<Homework> Homeworks => Set<Homework>();
        public DbSet<HomeworkQuestion> HomeworkQuestions => Set<HomeworkQuestion>();
        public DbSet<HomeworkTarget> HomeworkTargets => Set<HomeworkTarget>();
        public DbSet<HomeworkSubmission> HomeworkSubmissions => Set<HomeworkSubmission>();
        public DbSet<HomeworkAnswer> HomeworkAnswers => Set<HomeworkAnswer>();
        public DbSet<AnswerPhoto> AnswerPhotos => Set<AnswerPhoto>();
        public DbSet<HomeworkExtension> HomeworkExtensions => Set<HomeworkExtension>();
        public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
        public DbSet<QuizAttemptQuestion> QuizAttemptQuestions => Set<QuizAttemptQuestion>();

        public DbSet<Exam> Exams => Set<Exam>();
        public DbSet<ExamPaper> ExamPapers => Set<ExamPaper>();
        public DbSet<ChapterMaterial> ChapterMaterials => Set<ChapterMaterial>();
        public DbSet<ChatThread> ChatThreads => Set<ChatThread>();
        public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
        public DbSet<ParentMessage> ParentMessages => Set<ParentMessage>();
        public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
        public DbSet<ExamRule> ExamRules => Set<ExamRule>();
        public DbSet<ExamGroup> ExamGroups => Set<ExamGroup>();
        public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
        public DbSet<ExamAttemptQuestion> ExamAttemptQuestions => Set<ExamAttemptQuestion>();
        public DbSet<ExamPageEvent> ExamPageEvents => Set<ExamPageEvent>();

        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
        #endregion

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            ApplyTimestamps();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            ApplyTimestamps();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private void ApplyTimestamps()
        {
            var now = DateTime.UtcNow;
            foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
            {
                if (entry.State == EntityState.Added)
                    entry.Entity.CreatedAt = now;
                else if (entry.State == EntityState.Modified)
                    entry.Entity.UpdatedAt = now;
            }
        }
    }
}
