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
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ELearning.Core.Contracts
{
    // The current teacher's own database. What the services see: DbSets + SaveChanges.
    // EF Core's DbContext already is the unit of work, and each DbSet is the repository.
    public interface IELearningDbContext : IAsyncDisposable
    {
        DbSet<User> Users { get; }

        DbSet<Center> Centers { get; }
        DbSet<Group> Groups { get; }
        DbSet<GroupSchedule> GroupSchedules { get; }

        DbSet<Student> Students { get; }
        DbSet<SubscriptionPeriod> SubscriptionPeriods { get; }
        DbSet<JoinRequest> JoinRequests { get; }

        DbSet<AttendanceRecord> AttendanceRecords { get; }
        DbSet<MonthlyPayment> MonthlyPayments { get; }
        DbSet<LessonPayment> LessonPayments { get; }
        DbSet<TeacherSettings> TeacherSettings { get; }
        DbSet<TrackingColumn> TrackingColumns { get; }
        DbSet<TrackingMark> TrackingMarks { get; }

        DbSet<StaffAlert> StaffAlerts { get; }

        DbSet<Chapter> Chapters { get; }
        DbSet<Topic> Topics { get; }
        DbSet<Question> Questions { get; }
        DbSet<QuestionChoice> QuestionChoices { get; }
        DbSet<QuestionImage> QuestionImages { get; }

        DbSet<Homework> Homeworks { get; }
        DbSet<HomeworkQuestion> HomeworkQuestions { get; }
        DbSet<HomeworkTarget> HomeworkTargets { get; }
        DbSet<HomeworkSubmission> HomeworkSubmissions { get; }
        DbSet<HomeworkAnswer> HomeworkAnswers { get; }
        DbSet<AnswerPhoto> AnswerPhotos { get; }
        DbSet<HomeworkExtension> HomeworkExtensions { get; }
        DbSet<QuizAttempt> QuizAttempts { get; }
        DbSet<QuizAttemptQuestion> QuizAttemptQuestions { get; }

        DbSet<Exam> Exams { get; }
        DbSet<ExamPaper> ExamPapers { get; }
        DbSet<ChapterMaterial> ChapterMaterials { get; }
        DbSet<ChatThread> ChatThreads { get; }
        DbSet<ChatMessage> ChatMessages { get; }
        DbSet<ParentMessage> ParentMessages { get; }
        DbSet<ExamQuestion> ExamQuestions { get; }
        DbSet<ExamRule> ExamRules { get; }
        DbSet<ExamGroup> ExamGroups { get; }
        DbSet<ExamAttempt> ExamAttempts { get; }
        DbSet<ExamAttemptQuestion> ExamAttemptQuestions { get; }
        DbSet<ExamPageEvent> ExamPageEvents { get; }

        DbSet<AuditLog> AuditLogs { get; }

        // Used to forget prepared changes after a failed save, so the work can be tried again.
        ChangeTracker ChangeTracker { get; }

        DbSet<TEntity> Set<TEntity>() where TEntity : class;
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    }
}
