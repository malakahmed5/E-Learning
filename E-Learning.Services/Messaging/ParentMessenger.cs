using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Settings;
using ELearning.Core.Entities.Tracking;
using ELearning.Services.Points;
using ELearning.Services.Tracking;
using ELearningHub.Core.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ELearning.Services.Messaging
{
    // Module 8 (docs/15): writes, sends and records WhatsApp messages to parents.
    // Works on a given teacher database, so it is used both inside requests (closing a lesson, approving an exam)
    // and by the background job (missed homework, monthly reports).
    public class ParentMessenger
    {
        private readonly IWhatsAppSender _sender;
        private readonly TimeProvider _clock;
        private readonly ILogger<ParentMessenger> _logger;

        public ParentMessenger(IWhatsAppSender sender, TimeProvider clock, ILogger<ParentMessenger> logger)
        {
            _sender = sender;
            _clock = clock;
            _logger = logger;
        }

        public static bool IsOn(TeacherSettings settings, ParentMessageKind kind) => kind switch
        {
            ParentMessageKind.Absence => settings.SendAbsence,
            ParentMessageKind.MissedHomework => settings.SendMissedHomework,
            ParentMessageKind.ExamGrade => settings.SendExamGrade,
            ParentMessageKind.MonthlyReport => settings.SendMonthlyReport,
            _ => false,
        };

        // One message for one event. Nothing happens when the kind is off, the parent did not consent,
        // or this event was already handled (the event key is unique).
        public async Task SendAsync(IELearningDbContext db, IHubDbContext hub, int tenantId, ParentMessageKind kind, int studentId, string eventKey, Func<string, string> text)
        {
            var settings = await db.TeacherSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == TeacherSettings.SingleRowId) ?? new TeacherSettings();
            if (!IsOn(settings, kind))
                return;
            if (await db.ParentMessages.AnyAsync(m => m.EventKey == eventKey))
                return;

            var student = await db.Students.AsNoTracking()
                .Where(s => s.Id == studentId && s.User.IsActive)
                .Select(s => new { s.User.FullName, s.ParentWhatsApp, s.ParentConsentAt })
                .FirstOrDefaultAsync();
            if (student is null || student.ParentConsentAt is null || string.IsNullOrWhiteSpace(student.ParentWhatsApp))
                return;

            var message = new ParentMessage
            {
                StudentId = studentId,
                Kind = kind,
                ToNumber = student.ParentWhatsApp,
                Text = text(student.FullName),
                EventKey = eventKey,
            };

            var now = _clock.GetUtcNow().UtcDateTime;
            if (string.IsNullOrWhiteSpace(settings.WhatsAppNumber))
            {
                message.Status = ParentMessageStatus.NoNumber;
            }
            else if (!await MessagePackageService.TakeAsync(hub, tenantId, now))
            {
                // W5: no package or used up: not sent; the teacher sees how many in the WhatsApp page.
                message.Status = ParentMessageStatus.NoPackage;
            }
            else
            {
                var result = await _sender.SendAsync(settings.WhatsAppNumber, student.ParentWhatsApp, message.Text, CancellationToken.None);
                message.Status = result.Sent ? ParentMessageStatus.Sent : ParentMessageStatus.Failed;
                message.Error = result.Error;
                if (!result.Sent)
                {
                    _logger.LogWarning("WhatsApp message {Key} failed: {Error}", eventKey, result.Error);
                    await MessagePackageService.GiveBackAsync(hub, tenantId, now);
                }
            }

            db.ParentMessages.Add(message);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // The same event was handled at the same moment by another request: keep the first one.
                db.ParentMessages.Remove(message);
            }
        }

        // ---------- W6: absence, when the lesson is closed ----------

        public async Task AbsencesAsync(IELearningDbContext db, IHubDbContext hub, int tenantId, string teacher, int groupId, DateOnly date)
        {
            var absent = await db.AttendanceRecords.AsNoTracking()
                .Where(r => r.GroupId == groupId && r.LessonDate == date && r.Status == AttendanceStatus.Absent)
                .Select(r => r.StudentId)
                .ToListAsync();
            foreach (var studentId in absent)
                await SendAsync(db, hub, tenantId, ParentMessageKind.Absence, studentId, $"absence:{studentId}:{date:yyyy-MM-dd}", name => ParentMessageTexts.Absence(teacher, name, date));
        }

        // ---------- W6: the exam grade, after approval ----------

        public Task ExamGradeAsync(IELearningDbContext db, IHubDbContext hub, int tenantId, string teacher, int studentId, int examId, string exam, decimal score, int max)
        {
            // One message per exam and student, even with several attempts (the first approval).
            return SendAsync(db, hub, tenantId, ParentMessageKind.ExamGrade, studentId, $"exam:{examId}:{studentId}", name => ParentMessageTexts.ExamGrade(teacher, name, exam, score, max));
        }

        // ---------- Background job: missed homework and the monthly report ----------

        public async Task RunScheduledAsync(IELearningDbContext db, IHubDbContext hub, int tenantId, string teacher)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var settings = await db.TeacherSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == TeacherSettings.SingleRowId) ?? new TeacherSettings();

            if (settings.SendMissedHomework)
            {
                // Homework that closed in the last 7 days, for every active student of the group with nothing handed in.
                var since = now.AddDays(-7);
                var missed = await db.HomeworkTargets.AsNoTracking()
                    .Where(t => t.ClosesAt <= now && t.ClosesAt > since)
                    .SelectMany(t => db.Students.Where(s => s.GroupId == t.GroupId && s.User.IsActive && s.ActivatedAt != null && s.ActivatedAt < t.ClosesAt)
                        .Select(s => new { TargetId = t.Id, StudentId = s.Id, t.Homework.Title }))
                    .Where(x => !db.HomeworkSubmissions.Any(h => h.TargetId == x.TargetId && h.StudentId == x.StudentId && h.Status != SubmissionStatus.InProgress)
                                && !db.HomeworkExtensions.Any(e => e.TargetId == x.TargetId && e.StudentId == x.StudentId && e.ClosesAt > now))
                    .ToListAsync();
                foreach (var item in missed)
                    await SendAsync(db, hub, tenantId, ParentMessageKind.MissedHomework, item.StudentId, $"homework:{item.TargetId}:{item.StudentId}", name => ParentMessageTexts.MissedHomework(teacher, name, item.Title));
            }

            if (settings.SendMonthlyReport)
            {
                // W8: on the teacher's month-end day, from 6 pm Cairo time.
                var today = LessonCalendar.EgyptToday(_clock);
                var period = ParentMessageTexts.ReportPeriodEndingOn(today, settings.ReportDay);
                if (period is not null && now >= LessonCalendar.EgyptToUtc(today.ToDateTime(new TimeOnly(18, 0))))
                    await ReportsAsync(db, hub, tenantId, teacher, period.Value.From, period.Value.To);
            }
        }

        public async Task ReportsAsync(IELearningDbContext db, IHubDbContext hub, int tenantId, string teacher, DateOnly from, DateOnly to)
        {
            var end = to.AddDays(1);
            var fromUtc = LessonCalendar.EgyptToUtc(from.ToDateTime(TimeOnly.MinValue));
            var endUtc = LessonCalendar.EgyptToUtc(end.ToDateTime(TimeOnly.MinValue));
            var points = new PointsService(db, hub, null!, _clock);

            var students = await db.Students.AsNoTracking().Where(s => s.User.IsActive && s.ParentConsentAt != null && s.Group.IsActive)
                .Select(s => new { s.Id, s.GroupId, s.Group.GradeLevel })
                .ToListAsync();
            foreach (var grade in students.Select(s => s.GradeLevel).Distinct())
            {
                var scores = await points.ScoresAsync(grade, from, end);
                var ranked = PointsRules.Rank(scores, s => s.Points, s => s.Name);
                foreach (var student in students.Where(s => s.GradeLevel == grade))
                {
                    var records = await db.AttendanceRecords.AsNoTracking().Where(r => r.StudentId == student.Id && r.LessonDate >= from && r.LessonDate < end).Select(r => r.Status).ToListAsync();
                    var due = await db.HomeworkTargets.AsNoTracking().Where(t => t.GroupId == student.GroupId && t.LessonDate >= from && t.LessonDate < end).Select(t => t.Id).ToListAsync();
                    var handed = await db.HomeworkSubmissions.AsNoTracking()
                        .Where(h => h.StudentId == student.Id && due.Contains(h.TargetId) && h.Status != SubmissionStatus.InProgress)
                        .Select(h => new { h.Status, h.Score, Max = db.HomeworkQuestions.Where(q => q.HomeworkId == h.Target.HomeworkId).Sum(q => q.Points) })
                        .ToListAsync();
                    var exams = await db.ExamAttempts.AsNoTracking()
                        .Where(a => a.StudentId == student.Id && a.Status == SubmissionStatus.Approved && a.Exam.StartsAt >= fromUtc && a.Exam.StartsAt < endUtc && a.MaxScore > 0)
                        .Select(a => new { a.Score, a.MaxScore })
                        .ToListAsync();
                    var approvedHomework = handed.Where(h => h.Status == SubmissionStatus.Approved && h.Max > 0).ToList();
                    var mine = ranked.FirstOrDefault(r => r.Item.StudentId == student.Id);

                    var facts = new ParentMessageTexts.ReportFacts(
                        Lessons: records.Count,
                        Attended: records.Count(PointsRules.CountsAsAttended),
                        Absent: records.Count(r => r == AttendanceStatus.Absent),
                        HomeworkDue: due.Count,
                        HomeworkHandedIn: handed.Count,
                        HomeworkAverage: approvedHomework.Count == 0 ? null : Math.Round(approvedHomework.Average(h => PointsRules.Percent(h.Score ?? 0, h.Max)) * 100),
                        ExamAverage: exams.Count == 0 ? null : Math.Round(exams.Average(e => PointsRules.Percent(e.Score ?? 0, e.MaxScore)) * 100),
                        Points: mine.Item?.Points ?? 0,
                        Rank: mine.Item is null ? scores.Count : mine.Rank,
                        Of: scores.Count);
                    await SendAsync(db, hub, tenantId, ParentMessageKind.MonthlyReport, student.Id, $"report:{to:yyyy-MM-dd}:{student.Id}", name => ParentMessageTexts.MonthlyReport(teacher, name, from, to, facts));
                }
            }
        }
    }
}
