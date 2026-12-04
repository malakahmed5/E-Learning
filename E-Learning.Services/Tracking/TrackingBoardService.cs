using ELearning.Core.Contracts;
using ELearning.Core.Entities.Groups;
using ELearning.Core.Entities.Settings;
using ELearning.Services.Security;
using ELearning.Core.Entities.Tracking;
using ELearning.Core.Entities.Exams;
using ELearning.Services.Abstraction;
using ELearning.Services.Exams;
using ELearning.Shared.DTOs.Exams;
using ELearning.Services.Teaching;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Tracking;
using ELearning.Shared.Security;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Tracking
{
    // The assistant's monthly board: one group, one month.
    //
    // Every change request says the value it wants ("set to Late"), never "switch".
    // So when two people click the same cell at the same moment, both requests end
    // with a clear value, and sending a request twice changes nothing.
    //
    // The activity log is written by the database layer (AuditInterceptor), not here.
    public class TrackingBoardService : ITrackingBoardService
    {
        private readonly IELearningDbContext _database;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _clock;
        private readonly ELearning.Services.Messaging.ParentMessageHooks _messages;

        public TrackingBoardService(IELearningDbContext database, ICurrentUser currentUser, TimeProvider clock, ELearning.Services.Messaging.ParentMessageHooks messages)
        {
            _database = database;
            _currentUser = currentUser;
            _clock = clock;
            _messages = messages;
        }

        public async Task<Result<BoardDto>> GetBoardAsync(BoardQuery query)
        {
            var group = await _database.Groups
                .AsNoTracking()
                .Include(g => g.Schedules)
                .FirstOrDefaultAsync(g => g.Id == query.GroupId);
            if (group is null)
                return TeachingErrors.GroupNotFound;

            if (query.Filter == BoardFilter.NotDone && query.ColumnId is null)
                return TrackingErrors.ColumnRequired;

            // An assistant only sees the parts the teacher allowed; filters on hidden parts are refused.
            var canSeePayments = _currentUser.Can(AssistantPermission.Payments);
            var canUseColumns = _currentUser.Can(AssistantPermission.ExtraColumns);
            var canSeeHomework = _currentUser.Can(AssistantPermission.Exams);
            if ((query.Filter == BoardFilter.Unpaid && !canSeePayments) || (query.Filter == BoardFilter.NotDone && !canUseColumns)
                || (query.Filter == BoardFilter.MissedHomework && !canSeeHomework))
                return TrackingErrors.FilterNotAllowed;

            var today = LessonCalendar.EgyptToday(_clock);
            var monthStart = LessonCalendar.FirstOfMonth(query.Year, query.Month);
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);
            var paymentMode = await PaymentModeAsync();
            var lessonDates = LessonCalendar.LessonDatesInMonth(query.Year, query.Month, group.Schedules.Select(s => s.DayOfWeek));

            var columns = !canUseColumns ? [] : await ColumnsForGrade(group.GradeLevel)
                .OrderBy(c => c.CreatedAt)
                .ThenBy(c => c.Id)
                .Select(c => new BoardColumnDto { Id = c.Id, Name = c.Name })
                .ToListAsync();

            if (query.Filter == BoardFilter.NotDone && columns.All(c => c.Id != query.ColumnId))
                return TrackingErrors.ColumnNotFound;

            // Suspended students are not part of the daily work.
            var students = _database.Students
                .AsNoTracking()
                .Where(s => s.GroupId == group.Id && s.User.IsActive);

            var totalStudents = await students.CountAsync();

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim().ToLower();
                students = students.Where(s =>
                    s.User.FullName.ToLower().Contains(search) || s.User.PhoneNumber.Contains(search));
            }

            switch (query.Filter)
            {
                case BoardFilter.Unpaid when paymentMode == PaymentMode.PerLesson:
                    // Per lesson: attended a lesson this month that is not paid.
                    students = students.Where(s => _database.AttendanceRecords.Any(a =>
                        a.StudentId == s.Id && a.LessonDate >= monthStart && a.LessonDate <= monthEnd
                        && (a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late)
                        && !_database.LessonPayments.Any(p => p.StudentId == s.Id && p.LessonDate == a.LessonDate)));
                    break;

                case BoardFilter.Unpaid:
                    students = students.Where(s =>
                        !_database.MonthlyPayments.Any(p => p.StudentId == s.Id && p.Month == monthStart));
                    break;

                case BoardFilter.AbsentThisWeek:
                    var weekStart = LessonCalendar.WeekStart(today);
                    students = students.Where(s => _database.AttendanceRecords.Any(a =>
                        a.StudentId == s.Id && a.Status == AttendanceStatus.Absent && a.LessonDate >= weekStart && a.LessonDate <= today));
                    break;

                case BoardFilter.NotDone:
                    students = students.Where(s =>
                        !_database.TrackingMarks.Any(m => m.StudentId == s.Id && m.ColumnId == query.ColumnId));
                    break;

                case BoardFilter.MissedHomework:
                    // A homework of this month that is closed for the student (own new deadline included) without a hand-in.
                    var nowUtc = _clock.GetUtcNow().UtcDateTime;
                    students = students.Where(s => _database.HomeworkTargets.Any(t =>
                        t.GroupId == group.Id && t.LessonDate >= monthStart && t.LessonDate <= monthEnd
                        && (_database.HomeworkExtensions.Where(e => e.TargetId == t.Id && e.StudentId == s.Id).Select(e => (DateTime?)e.ClosesAt).FirstOrDefault() ?? t.ClosesAt) <= nowUtc
                        && !t.Submissions.Any(x => x.StudentId == s.Id && x.Status != SubmissionStatus.InProgress)));
                    break;
            }

            var rows = await students
                .OrderBy(s => s.User.FullName)
                .ThenBy(s => s.Id)
                .Select(s => new BoardRowDto { StudentId = s.Id, FullName = s.User.FullName, PhoneNumber = s.User.PhoneNumber })
                .ToListAsync();

            // Three queries for the whole table, instead of three per student.
            var studentIds = rows.Select(r => r.StudentId).ToList();
            var columnIds = columns.Select(c => c.Id).ToList();

            var attendance = await _database.AttendanceRecords
                .AsNoTracking()
                .Where(a => studentIds.Contains(a.StudentId) && a.LessonDate >= monthStart && a.LessonDate <= monthEnd)
                .Select(a => new { a.StudentId, a.LessonDate, a.Status })
                .ToListAsync();

            var paidStudentIds = !canSeePayments ? [] : (await _database.MonthlyPayments
                .Where(p => studentIds.Contains(p.StudentId) && p.Month == monthStart)
                .Select(p => p.StudentId)
                .ToListAsync()).ToHashSet();

            var paidLessons = !canSeePayments || paymentMode != PaymentMode.PerLesson ? [] : await _database.LessonPayments
                .Where(p => studentIds.Contains(p.StudentId) && p.LessonDate >= monthStart && p.LessonDate <= monthEnd)
                .Select(p => new { p.StudentId, p.LessonDate })
                .ToListAsync();
            var paidLessonsByStudent = paidLessons.ToLookup(p => p.StudentId);

            var marks = await _database.TrackingMarks
                .Where(m => studentIds.Contains(m.StudentId) && columnIds.Contains(m.ColumnId))
                .Select(m => new { m.StudentId, m.ColumnId })
                .ToListAsync();

            // Homework of the month (E13): one query for the lessons, one for the hand-ins, one for new deadlines.
            var homeworkTargets = !canSeeHomework ? [] : await _database.HomeworkTargets.AsNoTracking()
                .Where(t => t.GroupId == group.Id && t.LessonDate >= monthStart && t.LessonDate <= monthEnd)
                .Select(t => new { t.Id, t.LessonDate, t.OpensAt, t.ClosesAt, MaxScore = t.Homework.Questions.Sum(q => q.Points) })
                .ToListAsync();
            var targetIds = homeworkTargets.Select(t => t.Id).ToList();
            var handIns = targetIds.Count == 0 ? [] : await _database.HomeworkSubmissions.AsNoTracking()
                .Where(s => targetIds.Contains(s.TargetId) && studentIds.Contains(s.StudentId))
                .Select(s => new { s.TargetId, s.StudentId, s.Status, s.Score })
                .ToListAsync();
            var newDeadlines = targetIds.Count == 0 ? [] : await _database.HomeworkExtensions.AsNoTracking()
                .Where(e => targetIds.Contains(e.TargetId) && studentIds.Contains(e.StudentId))
                .Select(e => new { e.TargetId, e.StudentId, e.ClosesAt })
                .ToListAsync();
            var homeworkNow = _clock.GetUtcNow().UtcDateTime;

            var attendanceByStudent = attendance.ToLookup(a => a.StudentId);
            var marksByStudent = marks.ToLookup(m => m.StudentId);

            foreach (var row in rows)
            {
                row.Attendance = attendanceByStudent[row.StudentId]
                    .OrderBy(a => a.LessonDate)
                    .Select(a => new AttendanceCellDto { Date = a.LessonDate, Status = (AttendanceMark)a.Status })
                    .ToList();
                row.IsPaid = paidStudentIds.Contains(row.StudentId);
                row.PaidLessonDates = paidLessonsByStudent[row.StudentId].Select(p => p.LessonDate).Order().ToList();
                row.DoneColumnIds = marksByStudent[row.StudentId].Select(m => m.ColumnId).Order().ToList();
                row.Homework = homeworkTargets.OrderBy(t => t.LessonDate).Select(t =>
                {
                    var handIn = handIns.FirstOrDefault(h => h.TargetId == t.Id && h.StudentId == row.StudentId);
                    var closes = newDeadlines.FirstOrDefault(e => e.TargetId == t.Id && e.StudentId == row.StudentId)?.ClosesAt ?? t.ClosesAt;
                    var state = HomeworkRules.StateOf(homeworkNow, t.OpensAt, closes, handIn?.Status);
                    return new BoardHomeworkCellDto
                    {
                        Date = t.LessonDate,
                        State = state,
                        Score = state == StudentHomeworkState.Approved ? handIn!.Score : state == StudentHomeworkState.Missed ? 0 : null,
                        MaxScore = t.MaxScore,
                    };
                }).ToList();
            }

            return new BoardDto
            {
                PaymentMode = paymentMode.ToString(),
                Guests = await GuestsAsync(group.Id, monthStart, monthEnd),
                CanMarkAttendance = _currentUser.Can(AssistantPermission.Attendance),
                CanSeePayments = canSeePayments,
                CanUseColumns = canUseColumns,
                CanSeeHomework = canSeeHomework,
                GroupId = group.Id,
                GroupName = group.Name,
                GradeLevel = (int)group.GradeLevel,
                Year = query.Year,
                Month = query.Month,
                Today = today,
                LessonDates = lessonDates,
                Columns = columns,
                TotalStudents = totalStudents,
                Rows = rows,
            };
        }

        public async Task<Result> SetAttendanceAsync(SetAttendanceRequest request)
        {
            var student = await _database.Students
                .AsNoTracking()
                .Include(s => s.Group)
                .ThenInclude(g => g.Schedules)
                .FirstOrDefaultAsync(s => s.Id == request.StudentId);
            if (student is null)
                return TeachingErrors.StudentNotFound;

            var problem = CheckLessonDate(student.Group, request.Date);
            if (problem is not null)
                return problem;

            var existing = await _database.AttendanceRecords.AsNoTracking()
                .FirstOrDefaultAsync(a => a.StudentId == student.Id && a.LessonDate == request.Date);
            if (existing is not null && (existing.Status == AttendanceStatus.MadeUp || existing.MakeUpForDate is not null))
                return TrackingErrors.MakeUpRecord;

            await SaveWithOneRetryAsync(async () =>
            {
                var record = await _database.AttendanceRecords
                    .FirstOrDefaultAsync(a => a.StudentId == student.Id && a.LessonDate == request.Date);

                if (request.Status is null)
                {
                    if (record is not null)
                        _database.AttendanceRecords.Remove(record);
                }
                else if (record is null)
                {
                    _database.AttendanceRecords.Add(new AttendanceRecord
                    {
                        StudentId = student.Id,
                        GroupId = student.GroupId,
                        LessonDate = request.Date,
                        Status = (AttendanceStatus)request.Status.Value,
                    });
                }
                else
                {
                    // Unchanged values are not saved, so they do not create an activity log row.
                    record.Status = (AttendanceStatus)request.Status.Value;
                }
            });
            return Result.Ok();
        }

        public async Task<Result<CloseLessonResponse>> CloseLessonAsync(CloseLessonRequest request)
        {
            var group = await _database.Groups
                .AsNoTracking()
                .Include(g => g.Schedules)
                .FirstOrDefaultAsync(g => g.Id == request.GroupId);
            if (group is null)
                return TeachingErrors.GroupNotFound;

            var problem = CheckLessonDate(group, request.Date);
            if (problem is not null)
                return problem;

            var markedAbsent = 0;
            await SaveWithOneRetryAsync(async () =>
            {
                var emptyStudentIds = await _database.Students
                    .Where(s => s.GroupId == group.Id && s.User.IsActive)
                    .Where(s => !_database.AttendanceRecords.Any(a => a.StudentId == s.Id && a.LessonDate == request.Date))
                    .Select(s => s.Id)
                    .ToListAsync();

                foreach (var studentId in emptyStudentIds)
                {
                    _database.AttendanceRecords.Add(new AttendanceRecord
                    {
                        StudentId = studentId,
                        GroupId = group.Id,
                        LessonDate = request.Date,
                        Status = AttendanceStatus.Absent,
                    });
                }
                markedAbsent = emptyStudentIds.Count;
            });

            // Module 8 (W6): a WhatsApp message to the parent of each absent student (once per lesson).
            await _messages.LessonClosedAsync(group.Id, request.Date);
            return new CloseLessonResponse { MarkedAbsent = markedAbsent };
        }

        public async Task<Result> SetPaymentAsync(SetPaymentRequest request)
        {
            if (await PaymentModeAsync() == PaymentMode.PerLesson)
                return TrackingErrors.WrongPaymentMode;

            if (!await _database.Students.AnyAsync(s => s.Id == request.StudentId))
                return TeachingErrors.StudentNotFound;

            var month = LessonCalendar.FirstOfMonth(request.Year, request.Month);

            await SaveWithOneRetryAsync(async () =>
            {
                var payment = await _database.MonthlyPayments
                    .FirstOrDefaultAsync(p => p.StudentId == request.StudentId && p.Month == month);

                if (request.IsPaid && payment is null)
                    _database.MonthlyPayments.Add(new MonthlyPayment { StudentId = request.StudentId, Month = month });
                else if (!request.IsPaid && payment is not null)
                    _database.MonthlyPayments.Remove(payment);
            });
            return Result.Ok();
        }

        public async Task<Result> SetMarkAsync(SetMarkRequest request)
        {
            var student = await _database.Students
                .AsNoTracking()
                .Include(s => s.Group)
                .FirstOrDefaultAsync(s => s.Id == request.StudentId);
            if (student is null)
                return TeachingErrors.StudentNotFound;

            var column = await _database.TrackingColumns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.ColumnId);
            if (column is null)
                return TrackingErrors.ColumnNotFound;
            if (column.IsArchived)
                return TrackingErrors.ColumnArchived;
            if (column.GradeLevel is not null && column.GradeLevel != student.Group.GradeLevel)
                return TrackingErrors.ColumnGradeMismatch;

            await SaveWithOneRetryAsync(async () =>
            {
                var mark = await _database.TrackingMarks
                    .FirstOrDefaultAsync(m => m.ColumnId == column.Id && m.StudentId == student.Id);

                if (request.IsDone && mark is null)
                    _database.TrackingMarks.Add(new TrackingMark { ColumnId = column.Id, StudentId = student.Id });
                else if (!request.IsDone && mark is not null)
                    _database.TrackingMarks.Remove(mark);
            });
            return Result.Ok();
        }

        // ---------- Payment per lesson ----------

        public async Task<Result> SetLessonPaymentAsync(SetLessonPaymentRequest request)
        {
            if (await PaymentModeAsync() != PaymentMode.PerLesson)
                return TrackingErrors.WrongPaymentMode;

            var student = await _database.Students.AsNoTracking()
                .Include(s => s.Group).ThenInclude(g => g.Schedules)
                .FirstOrDefaultAsync(s => s.Id == request.StudentId);
            if (student is null)
                return TeachingErrors.StudentNotFound;

            // Paying ahead for a coming lesson is allowed; the date must still be a lesson of the group.
            if (student.Group.Schedules.All(s => s.DayOfWeek != request.Date.DayOfWeek))
                return TrackingErrors.NotALessonDay;

            await SaveWithOneRetryAsync(async () =>
            {
                var payment = await _database.LessonPayments
                    .FirstOrDefaultAsync(p => p.StudentId == student.Id && p.LessonDate == request.Date);

                if (request.IsPaid && payment is null)
                    _database.LessonPayments.Add(new LessonPayment { StudentId = student.Id, LessonDate = request.Date });
                else if (!request.IsPaid && payment is not null)
                    _database.LessonPayments.Remove(payment);
            });
            return Result.Ok();
        }

        // ---------- Make-up lessons (decision D4.6) ----------

        public async Task<Result> AddMakeUpAsync(MakeUpRequest request)
        {
            var student = await _database.Students.AsNoTracking()
                .Include(s => s.Group).ThenInclude(g => g.Schedules)
                .FirstOrDefaultAsync(s => s.Id == request.StudentId);
            if (student is null)
                return TeachingErrors.StudentNotFound;

            var host = await _database.Groups.AsNoTracking().Include(g => g.Schedules).FirstOrDefaultAsync(g => g.Id == request.HostGroupId);
            if (host is null)
                return TeachingErrors.GroupNotFound;

            if (host.Id == student.GroupId)
                return TrackingErrors.MakeUpSameGroup;
            if (host.GradeLevel != student.Group.GradeLevel)
                return TeachingErrors.GroupGradeMismatch;

            // The visit is a real lesson of the host group, and the missed lesson a real lesson of the student's group.
            var hostProblem = CheckLessonDate(host, request.Date);
            if (hostProblem is not null)
                return hostProblem;
            var missedProblem = CheckLessonDate(student.Group, request.ForDate);
            if (missedProblem is not null)
                return missedProblem;

            var visitDayTaken = await _database.AttendanceRecords.AnyAsync(a => a.StudentId == student.Id && a.LessonDate == request.Date);
            if (visitDayTaken)
                return TrackingErrors.AlreadyMarkedThatDay;

            await SaveWithOneRetryAsync(async () =>
            {
                _database.AttendanceRecords.Add(new AttendanceRecord
                {
                    StudentId = student.Id,
                    GroupId = host.Id,
                    LessonDate = request.Date,
                    Status = AttendanceStatus.Present,
                    MakeUpForDate = request.ForDate,
                });

                // The missed lesson no longer counts as absent.
                var missed = await _database.AttendanceRecords.FirstOrDefaultAsync(a => a.StudentId == student.Id && a.LessonDate == request.ForDate);
                if (missed is null)
                {
                    _database.AttendanceRecords.Add(new AttendanceRecord
                    {
                        StudentId = student.Id,
                        GroupId = student.GroupId,
                        LessonDate = request.ForDate,
                        Status = AttendanceStatus.MadeUp,
                    });
                }
                else
                {
                    missed.Status = AttendanceStatus.MadeUp;
                }
            });
            return Result.Ok();
        }

        public async Task<Result> RemoveMakeUpAsync(int studentId, DateOnly date)
        {
            var visit = await _database.AttendanceRecords.FirstOrDefaultAsync(a =>
                a.StudentId == studentId && a.LessonDate == date && a.MakeUpForDate != null);
            if (visit is null)
                return TrackingErrors.MakeUpNotFound;

            // The missed lesson counts as absent again.
            var missed = await _database.AttendanceRecords.FirstOrDefaultAsync(a =>
                a.StudentId == studentId && a.LessonDate == visit.MakeUpForDate && a.Status == AttendanceStatus.MadeUp);
            if (missed is not null)
                missed.Status = AttendanceStatus.Absent;

            _database.AttendanceRecords.Remove(visit);
            await _database.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<Result<List<MakeUpCandidateDto>>> ListMakeUpCandidatesAsync(int groupId, string? search)
        {
            var group = await _database.Groups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == groupId);
            if (group is null)
                return TeachingErrors.GroupNotFound;

            var students = _database.Students.AsNoTracking()
                .Where(s => s.GroupId != groupId && s.Group.GradeLevel == group.GradeLevel && s.User.IsActive);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var text = search.Trim().ToLower();
                students = students.Where(s => s.User.FullName.ToLower().Contains(text) || s.User.PhoneNumber.Contains(text));
            }

            return await students
                .OrderBy(s => s.User.FullName)
                .Take(20)
                .Select(s => new MakeUpCandidateDto
                {
                    StudentId = s.Id,
                    FullName = s.User.FullName,
                    PhoneNumber = s.User.PhoneNumber,
                    GroupName = s.Group.Name,
                })
                .ToListAsync();
        }

        private Task<List<BoardGuestDto>> GuestsAsync(int groupId, DateOnly monthStart, DateOnly monthEnd)
        {
            return _database.AttendanceRecords.AsNoTracking()
                .Where(a => a.GroupId == groupId && a.MakeUpForDate != null && a.LessonDate >= monthStart && a.LessonDate <= monthEnd)
                .OrderBy(a => a.LessonDate)
                .Select(a => new BoardGuestDto
                {
                    StudentId = a.StudentId,
                    FullName = a.Student.User.FullName,
                    GroupName = a.Student.Group.Name,
                    Date = a.LessonDate,
                    ForDate = a.MakeUpForDate!.Value,
                })
                .ToListAsync();
        }

        // ---------- QR cards (decisions D2.4, D4.5) ----------

        // Marks the student of the scanned card present today. A student of another group is refused
        // (the website then offers a make-up), and a student already marked today stays as marked.
        public async Task<Result<ScanResultDto>> ScanAsync(ScanCardRequest request)
        {
            var code = request.CardCode.Trim().ToUpperInvariant();
            var student = await _database.Students.AsNoTracking()
                .Include(s => s.User)
                .Include(s => s.Group).ThenInclude(g => g.Schedules)
                .FirstOrDefaultAsync(s => s.CardCode == code);
            if (student is null)
                return TrackingErrors.CardNotFound;
            if (!student.User.IsActive)
                return TrackingErrors.CardSuspended;
            if (student.GroupId != request.GroupId)
                return TrackingErrors.CardOtherGroup(student.User.FullName, student.Group.Name);

            var today = LessonCalendar.EgyptToday(_clock);
            var problem = CheckLessonDate(student.Group, today);
            if (problem is not null)
                return problem;

            var existing = await _database.AttendanceRecords.AsNoTracking()
                .FirstOrDefaultAsync(a => a.StudentId == student.Id && a.LessonDate == today);
            if (existing is not null)
                return new ScanResultDto { StudentId = student.Id, FullName = student.User.FullName, Status = (AttendanceMark)existing.Status, AlreadyMarked = true };

            var set = await SetAttendanceAsync(new SetAttendanceRequest { StudentId = student.Id, Date = today, Status = AttendanceMark.Present });
            if (set.IsFailure)
                return set.Errors.ToList();

            return new ScanResultDto { StudentId = student.Id, FullName = student.User.FullName, Status = AttendanceMark.Present };
        }

        // The cards of a group, ready to print. Students without a card code get one now.
        public async Task<Result<List<StudentCardDto>>> ListCardsAsync(int groupId)
        {
            var group = await _database.Groups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == groupId);
            if (group is null)
                return TeachingErrors.GroupNotFound;

            var students = await _database.Students
                .Include(s => s.User)
                .Where(s => s.GroupId == groupId && s.User.IsActive)
                .OrderBy(s => s.User.FullName)
                .ToListAsync();

            if (students.Any(s => s.CardCode is null))
            {
                foreach (var student in students.Where(s => s.CardCode is null))
                    student.CardCode = SecureCode.Generate();
                await _database.SaveChangesAsync();
            }

            return students.Select(s => new StudentCardDto
            {
                StudentId = s.Id,
                FullName = s.User.FullName,
                GroupName = group.Name,
                GradeLevel = (int)group.GradeLevel,
                CardCode = s.CardCode!,
            }).ToList();
        }

        private async Task<PaymentMode> PaymentModeAsync()
        {
            var mode = await _database.TeacherSettings.AsNoTracking()
                .Where(s => s.Id == TeacherSettings.SingleRowId)
                .Select(s => s.PaymentMode)
                .FirstOrDefaultAsync();
            return mode ?? PaymentMode.PerMonth;
        }

        // Attendance is only for a lesson day of the group, and only once the day has come.
        private Error? CheckLessonDate(Group group, DateOnly date)
        {
            if (group.Schedules.All(s => s.DayOfWeek != date.DayOfWeek))
                return TrackingErrors.NotALessonDay;

            if (date > LessonCalendar.EgyptToday(_clock))
                return TrackingErrors.FutureLesson;

            return null;
        }

        private IQueryable<TrackingColumn> ColumnsForGrade(GradeLevel gradeLevel)
        {
            return _database.TrackingColumns
                .AsNoTracking()
                .Where(c => !c.IsArchived && (c.GradeLevel == null || c.GradeLevel == gradeLevel));
        }

        // Prepares the change and saves it. If someone else saved the same row a moment earlier
        // (the unique index refuses a second row, or the row to remove is already gone),
        // the prepared change is forgotten and prepared again from what is now in the database.
        private async Task SaveWithOneRetryAsync(Func<Task> prepareChange)
        {
            await prepareChange();
            try
            {
                await _database.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                _database.ChangeTracker.Clear();
                await prepareChange();
                await _database.SaveChangesAsync();
            }
        }
    }
}
