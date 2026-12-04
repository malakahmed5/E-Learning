using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Settings;
using ELearning.Core.Entities.Tracking;
using ELearning.Services.Abstraction;
using ELearning.Services.Tracking;
using ELearning.Shared.DTOs.Points;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Points
{
    // Module 7 (docs/14: P8, P9): the teacher's month at a glance — attendance, money, grades, weak questions and
    // topics, and the students who need follow-up. Teacher only (it shows money).
    public class AnalyticsService : IAnalyticsService
    {
        private readonly IELearningDbContext _database;
        private readonly TimeProvider _clock;

        public AnalyticsService(IELearningDbContext database, TimeProvider clock)
        {
            _database = database;
            _clock = clock;
        }

        public async Task<AnalyticsDto> GetAsync(DateOnly? month)
        {
            var today = LessonCalendar.EgyptToday(_clock);
            var from = month is null ? new DateOnly(today.Year, today.Month, 1) : new DateOnly(month.Value.Year, month.Value.Month, 1);
            var to = from.AddMonths(1);
            var fromUtc = LessonCalendar.EgyptToUtc(from.ToDateTime(TimeOnly.MinValue));
            var toUtc = LessonCalendar.EgyptToUtc(to.ToDateTime(TimeOnly.MinValue));
            var now = _clock.GetUtcNow().UtcDateTime;
            var settings = await _database.TeacherSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == TeacherSettings.SingleRowId) ?? new TeacherSettings();

            var groups = await _database.Groups.AsNoTracking().Where(g => g.IsActive).OrderBy(g => g.GradeLevel).ThenBy(g => g.Name)
                .Select(g => new { g.Id, g.Name }).ToListAsync();
            var students = await _database.Students.AsNoTracking().Where(s => s.User.IsActive && s.Group.IsActive)
                .Select(s => new { s.Id, s.User.FullName, s.GroupId, GroupName = s.Group.Name }).ToListAsync();
            var studentIds = students.Select(s => s.Id).ToList();
            string NameOf(int id) => students.FirstOrDefault(s => s.Id == id)?.FullName ?? "";
            string GroupOf(int id) => students.FirstOrDefault(s => s.Id == id)?.GroupName ?? "";

            var result = new AnalyticsDto { Month = from, PaymentMode = settings.PaymentMode?.ToString() };

            // ---------- Attendance ----------
            var records = await _database.AttendanceRecords.AsNoTracking()
                .Where(r => r.LessonDate >= from && r.LessonDate < to)
                .Select(r => new { r.StudentId, r.GroupId, r.LessonDate, r.Status })
                .ToListAsync();
            result.Attendance = groups.Select(g =>
            {
                var mine = records.Where(r => r.GroupId == g.Id).ToList();
                var attended = mine.Count(r => PointsRules.CountsAsAttended(r.Status));
                return new GroupAttendanceDto
                {
                    GroupId = g.Id,
                    GroupName = g.Name,
                    Lessons = mine.Select(r => r.LessonDate).Distinct().Count(),
                    Present = mine.Count(r => r.Status == AttendanceStatus.Present),
                    Late = mine.Count(r => r.Status == AttendanceStatus.Late),
                    Absent = mine.Count(r => r.Status == AttendanceStatus.Absent),
                    MadeUp = mine.Count(r => r.Status == AttendanceStatus.MadeUp),
                    Rate = mine.Count == 0 ? 0 : (int)Math.Round(attended * 100.0 / mine.Count),
                };
            }).ToList();
            result.MostAbsent = records.Where(r => r.Status == AttendanceStatus.Absent && studentIds.Contains(r.StudentId))
                .GroupBy(r => r.StudentId)
                .Select(g => new StudentCountDto { StudentId = g.Key, StudentName = NameOf(g.Key), GroupName = GroupOf(g.Key), Count = g.Count() })
                .OrderByDescending(s => s.Count).ThenBy(s => s.StudentName)
                .Take(10)
                .ToList();

            // ---------- Money ----------
            HashSet<int> unpaid;
            var unpaidCounts = new Dictionary<int, int>();
            if (settings.PaymentMode == PaymentMode.PerLesson)
            {
                // Per lesson: every attended lesson of the month should have its payment tick.
                var paidLessons = await _database.LessonPayments.AsNoTracking().Where(p => p.LessonDate >= from && p.LessonDate < to)
                    .Select(p => new { p.StudentId, p.LessonDate }).ToListAsync();
                foreach (var record in records.Where(r => PointsRules.CountsAsAttended(r.Status) && studentIds.Contains(r.StudentId)))
                {
                    if (!paidLessons.Any(p => p.StudentId == record.StudentId && p.LessonDate == record.LessonDate))
                        unpaidCounts[record.StudentId] = unpaidCounts.GetValueOrDefault(record.StudentId) + 1;
                }
                unpaid = unpaidCounts.Keys.ToHashSet();
            }
            else
            {
                var paid = (await _database.MonthlyPayments.AsNoTracking().Where(p => p.Month == from).Select(p => p.StudentId).ToListAsync()).ToHashSet();
                unpaid = studentIds.Where(id => !paid.Contains(id)).ToHashSet();
                foreach (var id in unpaid)
                    unpaidCounts[id] = 1;
            }
            result.Money = groups.Select(g =>
            {
                var inGroup = students.Where(s => s.GroupId == g.Id).Select(s => s.Id).ToList();
                var notPaid = inGroup.Count(unpaid.Contains);
                return new GroupMoneyDto { GroupId = g.Id, GroupName = g.Name, Students = inGroup.Count, Unpaid = notPaid, Paid = inGroup.Count - notPaid };
            }).ToList();
            result.Unpaid = unpaid.Select(id => new StudentCountDto { StudentId = id, StudentName = NameOf(id), GroupName = GroupOf(id), Count = unpaidCounts.GetValueOrDefault(id) })
                .OrderBy(s => s.GroupName).ThenBy(s => s.StudentName).Take(100).ToList();

            // ---------- Grades ----------
            var homework = await _database.HomeworkSubmissions.AsNoTracking()
                .Where(s => s.Status == SubmissionStatus.Approved && s.Target.LessonDate >= from && s.Target.LessonDate < to)
                .Select(s => new { s.Target.GroupId, s.Score, MaxScore = _database.HomeworkQuestions.Where(q => q.HomeworkId == s.Target.HomeworkId).Sum(q => q.Points) })
                .ToListAsync();
            var exams = await _database.ExamAttempts.AsNoTracking()
                .Where(a => a.Status == SubmissionStatus.Approved && a.Exam.StartsAt >= fromUtc && a.Exam.StartsAt < toUtc)
                .Select(a => new { a.Student.GroupId, a.Score, a.MaxScore })
                .ToListAsync();
            int? Average(IEnumerable<(decimal? Score, int Max)> items)
            {
                var list = items.Where(i => i.Max > 0).ToList();
                return list.Count == 0 ? null : (int)Math.Round(list.Average(i => (double)PointsRules.Percent(i.Score ?? 0, i.Max)) * 100);
            }
            result.Grades = groups.Select(g => new GroupGradesDto
            {
                GroupId = g.Id,
                GroupName = g.Name,
                HomeworkAverage = Average(homework.Where(h => h.GroupId == g.Id).Select(h => (h.Score, h.MaxScore))),
                ExamAverage = Average(exams.Where(e => e.GroupId == g.Id).Select(e => (e.Score, e.MaxScore))),
            }).ToList();

            // Weakest questions and topics: graded answers of approved results this month (answer sheets of PDF exams included).
            var examAnswers = await _database.ExamAttemptQuestions.AsNoTracking()
                .Where(q => q.Attempt.Status == SubmissionStatus.Approved && q.Attempt.Exam.StartsAt >= fromUtc && q.Attempt.Exam.StartsAt < toUtc && q.AwardedPoints != null && q.Points > 0)
                .Select(q => new { q.QuestionId, Rate = q.AwardedPoints!.Value / q.Points })
                .ToListAsync();
            var homeworkAnswers = await _database.HomeworkAnswers.AsNoTracking()
                .Where(a => a.Submission.Status == SubmissionStatus.Approved && a.Submission.Target.LessonDate >= from && a.Submission.Target.LessonDate < to && a.AwardedPoints != null)
                .Select(a => new
                {
                    a.QuestionId,
                    a.AwardedPoints,
                    Points = _database.HomeworkQuestions.Where(q => q.HomeworkId == a.Submission.Target.HomeworkId && q.QuestionId == a.QuestionId).Select(q => q.Points).FirstOrDefault(),
                })
                .ToListAsync();
            var answers = examAnswers.Select(a => (a.QuestionId, Rate: a.Rate))
                .Concat(homeworkAnswers.Where(a => a.Points > 0).Select(a => (a.QuestionId, Rate: a.AwardedPoints!.Value / a.Points)))
                .ToList();
            var questionIds = answers.Select(a => a.QuestionId).Distinct().ToList();
            var questions = await _database.Questions.AsNoTracking().Where(q => questionIds.Contains(q.Id))
                .Select(q => new { q.Id, q.Text, q.IsAnswerSheet, Chapter = q.Chapter != null ? q.Chapter.Name : null, Topic = q.Topic != null ? q.Topic.Name : null })
                .ToListAsync();
            result.WeakQuestions = answers.GroupBy(a => a.QuestionId)
                .Where(g => g.Count() >= 3)
                .Select(g => new { g.Key, Count = g.Count(), Rate = g.Average(a => a.Rate) })
                .OrderBy(g => g.Rate).ThenByDescending(g => g.Count)
                .Take(5)
                .Select(g =>
                {
                    var question = questions.First(q => q.Id == g.Key);
                    return new WeakQuestionDto { QuestionId = g.Key, Text = question.Text, ChapterName = question.Chapter, TopicName = question.Topic, Answers = g.Count, Rate = (int)Math.Round(g.Rate * 100) };
                })
                .ToList();
            result.WeakTopics = answers
                .Select(a => (a.Rate, Name: questions.First(q => q.Id == a.QuestionId) is var q ? (q.Topic ?? q.Chapter) : null))
                .Where(a => a.Name is not null)
                .GroupBy(a => a.Name!)
                .Where(g => g.Count() >= 3)
                .Select(g => new WeakTopicDto { Name = g.Key, Answers = g.Count(), Rate = (int)Math.Round(g.Average(a => a.Rate) * 100) })
                .OrderBy(t => t.Rate)
                .Take(5)
                .ToList();

            // ---------- Needs follow-up (P9) ----------
            result.FollowUp = await FollowUpAsync(students.Select(s => (s.Id, s.FullName, s.GroupId, s.GroupName)).ToList(), settings, from, to, now);
            return result;
        }

        private async Task<List<FollowUpDto>> FollowUpAsync(List<(int Id, string Name, int GroupId, string GroupName)> students, TeacherSettings settings, DateOnly from, DateOnly to, DateTime now)
        {
            var ids = students.Select(s => s.Id).ToList();

            // The latest recorded lessons of each student (enough to see the latest run of absences).
            var since = from.AddMonths(-2);
            var recent = await _database.AttendanceRecords.AsNoTracking()
                .Where(r => ids.Contains(r.StudentId) && r.LessonDate >= since)
                .Select(r => new { r.StudentId, r.LessonDate, r.Status })
                .ToListAsync();

            // Homework of the month that closed for the student with nothing handed in.
            var targets = await _database.HomeworkTargets.AsNoTracking()
                .Where(t => t.LessonDate >= from && t.LessonDate < to && t.ClosesAt < now)
                .Select(t => new { t.Id, t.GroupId })
                .ToListAsync();
            var targetIds = targets.Select(t => t.Id).ToList();
            var handedIn = await _database.HomeworkSubmissions.AsNoTracking()
                .Where(s => targetIds.Contains(s.TargetId) && s.Status != SubmissionStatus.InProgress)
                .Select(s => new { s.TargetId, s.StudentId })
                .ToListAsync();
            var extended = await _database.HomeworkExtensions.AsNoTracking()
                .Where(e => targetIds.Contains(e.TargetId) && e.ClosesAt > now)
                .Select(e => new { e.TargetId, e.StudentId })
                .ToListAsync();

            // Approved exam percentages, oldest first.
            var examPercents = await _database.ExamAttempts.AsNoTracking()
                .Where(a => ids.Contains(a.StudentId) && a.Status == SubmissionStatus.Approved && a.MaxScore > 0)
                .OrderBy(a => a.Exam.StartsAt)
                .Select(a => new { a.StudentId, a.Score, a.MaxScore })
                .ToListAsync();

            var list = new List<FollowUpDto>();
            foreach (var student in students)
            {
                var inARow = PointsRules.AbsencesInARow(recent.Where(r => r.StudentId == student.Id).Select(r => (r.LessonDate, r.Status)));
                var missed = targets.Count(t => t.GroupId == student.GroupId
                                                && !handedIn.Any(h => h.TargetId == t.Id && h.StudentId == student.Id)
                                                && !extended.Any(e => e.TargetId == t.Id && e.StudentId == student.Id));
                var percents = examPercents.Where(e => e.StudentId == student.Id).Select(e => PointsRules.Percent(e.Score ?? 0, e.MaxScore)).ToList();
                var dropped = PointsRules.GradesDropped(percents, settings.FollowUpGradePercent);

                var item = new FollowUpDto
                {
                    StudentId = student.Id,
                    StudentName = student.Name,
                    GroupName = student.GroupName,
                    AbsencesInARow = inARow >= settings.FollowUpAbsencesInARow ? inARow : 0,
                    MissedHomeworks = missed >= settings.FollowUpMissedHomeworks ? missed : 0,
                    GradesDropped = dropped,
                };
                if (item.AbsencesInARow > 0 || item.MissedHomeworks > 0 || item.GradesDropped)
                    list.Add(item);
            }
            return list.OrderByDescending(f => (f.AbsencesInARow > 0 ? 1 : 0) + (f.MissedHomeworks > 0 ? 1 : 0) + (f.GradesDropped ? 1 : 0))
                .ThenBy(f => f.GroupName).ThenBy(f => f.StudentName).ToList();
        }
    }
}
