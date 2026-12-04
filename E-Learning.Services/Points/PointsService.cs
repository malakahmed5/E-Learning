using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Groups;
using ELearning.Core.Entities.Settings;
using ELearning.Services.Abstraction;
using ELearning.Services.Exams;
using ELearning.Services.Tracking;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Points;
using ELearningHub.Core.Contracts;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Points
{
    // Module 7 (docs/14: P1–P7): points per student and the leaderboards (this month, and the term).
    public class PointsService : IPointsService
    {
        private readonly IELearningDbContext _database;
        private readonly IHubDbContext _hub;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _clock;

        public PointsService(IELearningDbContext database, IHubDbContext hub, ICurrentUser currentUser, TimeProvider clock)
        {
            _database = database;
            _hub = hub;
            _currentUser = currentUser;
            _clock = clock;
        }

        // ---------- Settings (P2, P9) ----------

        public async Task<PointsSettingsDto> GetSettingsAsync()
        {
            var s = await _database.TeacherSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == TeacherSettings.SingleRowId) ?? new TeacherSettings();
            return new PointsSettingsDto
            {
                AttendancePoints = s.AttendancePoints,
                HomeworkOnTimePoints = s.HomeworkOnTimePoints,
                HomeworkMarkPoints = s.HomeworkMarkPoints,
                ExamMarkPoints = s.ExamMarkPoints,
                FollowUpAbsencesInARow = s.FollowUpAbsencesInARow,
                FollowUpMissedHomeworks = s.FollowUpMissedHomeworks,
                FollowUpGradePercent = s.FollowUpGradePercent,
            };
        }

        public async Task<PointsSettingsDto> SetSettingsAsync(PointsSettingsDto request)
        {
            var s = await _database.TeacherSettings.FirstOrDefaultAsync(x => x.Id == TeacherSettings.SingleRowId);
            if (s is null)
            {
                s = new TeacherSettings { Id = TeacherSettings.SingleRowId };
                _database.TeacherSettings.Add(s);
            }
            s.AttendancePoints = request.AttendancePoints;
            s.HomeworkOnTimePoints = request.HomeworkOnTimePoints;
            s.HomeworkMarkPoints = request.HomeworkMarkPoints;
            s.ExamMarkPoints = request.ExamMarkPoints;
            s.FollowUpAbsencesInARow = request.FollowUpAbsencesInARow;
            s.FollowUpMissedHomeworks = request.FollowUpMissedHomeworks;
            s.FollowUpGradePercent = request.FollowUpGradePercent;
            await _database.SaveChangesAsync();
            return await GetSettingsAsync();
        }

        // ---------- Leaderboards (P4–P7) ----------

        public async Task<Result<LeaderboardDto>> LeaderboardAsync(int gradeLevel, bool term)
        {
            if (gradeLevel is < 1 or > 6)
                return Error.Validation("Points.GradeLevel", "Choose a school year.");
            return await BuildAsync((GradeLevel)gradeLevel, term, meStudentId: null);
        }

        public async Task<Result<LeaderboardDto>> MyLeaderboardAsync(bool term)
        {
            var me = await _database.Students.AsNoTracking()
                .Where(s => s.UserId == _currentUser.TenantUserId)
                .Select(s => new { s.Id, s.Group.GradeLevel, s.AccessEndsAt })
                .FirstOrDefaultAsync();
            if (me is null)
                return ExamErrors.NotAStudent;
            if (me.AccessEndsAt is null || me.AccessEndsAt <= _clock.GetUtcNow().UtcDateTime)
                return ExamErrors.SubscriptionNeeded;
            return await BuildAsync(me.GradeLevel, term, me.Id);
        }

        private async Task<LeaderboardDto> BuildAsync(GradeLevel grade, bool term, int? meStudentId)
        {
            var (from, to) = await PeriodAsync(term);
            var scores = await ScoresAsync(grade, from, to);

            var visible = scores.Where(s => !s.Hidden).ToList();
            var ranked = PointsRules.Rank(visible, s => s.Points, s => s.Name);
            var board = new LeaderboardDto
            {
                Period = term ? "Term" : "Month",
                From = from,
                To = to.AddDays(-1),
                GradeLevel = (int)grade,
                Top = ranked.Where(r => r.Rank <= 10).Take(10).Select(r => Entry(r.Item, r.Rank)).ToList(),
                Groups = visible.GroupBy(s => new { s.GroupId, s.GroupName }).OrderBy(g => g.Key.GroupName)
                    .Select(g => new GroupLeadersDto
                    {
                        GroupId = g.Key.GroupId,
                        GroupName = g.Key.GroupName,
                        Top = PointsRules.Rank(g, s => s.Points, s => s.Name).Where(r => r.Rank <= 3).Take(3).Select(r => Entry(r.Item, r.Rank)).ToList(),
                    }).ToList(),
            };

            if (meStudentId is not null)
            {
                var mine = scores.FirstOrDefault(s => s.StudentId == meStudentId);
                if (mine is not null)
                {
                    // A hidden student still sees their own place among the shown students.
                    var others = visible.Where(s => s.StudentId != mine.StudentId).ToList();
                    var group = others.Where(s => s.GroupId == mine.GroupId).ToList();
                    board.Me = new MyPlaceDto
                    {
                        Points = mine.Points,
                        Rank = 1 + others.Count(s => s.Points > mine.Points),
                        Of = others.Count + 1,
                        GroupRank = 1 + group.Count(s => s.Points > mine.Points),
                        GroupOf = group.Count + 1,
                    };
                }
            }
            return board;
        }

        private static LeaderEntryDto Entry(StudentScore s, int rank) => new()
        {
            Rank = rank,
            StudentId = s.StudentId,
            StudentName = s.Name,
            GroupName = s.GroupName,
            Points = s.Points,
        };

        // P6: this month (Egypt's calendar), or the current term (the owner's academic terms); without a term, since September.
        private async Task<(DateOnly From, DateOnly To)> PeriodAsync(bool term)
        {
            var today = LessonCalendar.EgyptToday(_clock);
            if (!term)
            {
                var first = new DateOnly(today.Year, today.Month, 1);
                return (first, first.AddMonths(1));
            }
            var current = await _hub.AcademicTerms.AsNoTracking()
                .Where(t => t.StartDate <= today && today <= t.EndDate)
                .Select(t => new { t.StartDate, t.EndDate })
                .FirstOrDefaultAsync();
            if (current is not null)
                return (current.StartDate, current.EndDate.AddDays(1));
            var september = new DateOnly(today.Month >= 9 ? today.Year : today.Year - 1, 9, 1);
            return (september, today.AddDays(1));
        }

        internal sealed record StudentScore(int StudentId, string Name, int GroupId, string GroupName, bool Hidden, decimal Points);

        // Every active student of the year with their points for [from, to).
        internal async Task<List<StudentScore>> ScoresAsync(GradeLevel grade, DateOnly from, DateOnly to)
        {
            var settings = await _database.TeacherSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == TeacherSettings.SingleRowId);
            var values = PointValues.Of(settings);
            var fromUtc = LessonCalendar.EgyptToUtc(from.ToDateTime(TimeOnly.MinValue));
            var toUtc = LessonCalendar.EgyptToUtc(to.ToDateTime(TimeOnly.MinValue));

            var students = await _database.Students.AsNoTracking()
                .Where(s => s.User.IsActive && s.Group.GradeLevel == grade && s.Group.IsActive)
                .Select(s => new { s.Id, s.User.FullName, s.GroupId, GroupName = s.Group.Name, s.HideFromHonorBoard })
                .ToListAsync();
            var ids = students.Select(s => s.Id).ToList();

            var attended = await _database.AttendanceRecords.AsNoTracking()
                .Where(r => ids.Contains(r.StudentId) && r.LessonDate >= from && r.LessonDate < to
                            && (r.Status == Core.Entities.Tracking.AttendanceStatus.Present || r.Status == Core.Entities.Tracking.AttendanceStatus.Late || r.Status == Core.Entities.Tracking.AttendanceStatus.MadeUp))
                .GroupBy(r => r.StudentId)
                .Select(g => new { StudentId = g.Key, Count = g.Count() })
                .ToListAsync();

            // Approved homework of lessons in the period. On time = handed in before the (possibly extended) deadline.
            var homework = await _database.HomeworkSubmissions.AsNoTracking()
                .Where(s => ids.Contains(s.StudentId) && s.Status == SubmissionStatus.Approved && s.Target.LessonDate >= from && s.Target.LessonDate < to)
                .Select(s => new
                {
                    s.StudentId,
                    s.Score,
                    s.SubmittedAt,
                    Deadline = _database.HomeworkExtensions.Where(e => e.TargetId == s.TargetId && e.StudentId == s.StudentId).Max(e => (DateTime?)e.ClosesAt) ?? s.Target.ClosesAt,
                    MaxScore = _database.HomeworkQuestions.Where(q => q.HomeworkId == s.Target.HomeworkId).Sum(q => q.Points),
                })
                .ToListAsync();

            // The best approved attempt of each exam that started in the period.
            var exams = await _database.ExamAttempts.AsNoTracking()
                .Where(a => ids.Contains(a.StudentId) && a.Status == SubmissionStatus.Approved && a.Exam.StartsAt >= fromUtc && a.Exam.StartsAt < toUtc)
                .GroupBy(a => new { a.StudentId, a.ExamId })
                .Select(g => new { g.Key.StudentId, Score = g.Max(a => a.Score ?? 0), MaxScore = g.Max(a => a.MaxScore) })
                .ToListAsync();

            return students.Select(s => new StudentScore(
                s.Id,
                s.FullName,
                s.GroupId,
                s.GroupName,
                s.HideFromHonorBoard,
                PointsRules.Total(
                    values,
                    attended.FirstOrDefault(a => a.StudentId == s.Id)?.Count ?? 0,
                    homework.Where(h => h.StudentId == s.Id).Select(h => new PointsRules.HomeworkResult(h.SubmittedAt is not null && h.SubmittedAt <= h.Deadline, h.Score ?? 0, h.MaxScore)),
                    exams.Where(e => e.StudentId == s.Id).Select(e => new PointsRules.ExamResult(e.Score, e.MaxScore)))))
                .ToList();
        }
    }
}
