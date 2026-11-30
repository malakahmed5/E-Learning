using ELearning.IntegrationTests.Infrastructure;
using ELearning.Services.Tracking;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Teaching;
using ELearning.Shared.DTOs.Tracking;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ELearning.IntegrationTests.Tracking
{
    // The monthly board: attendance, the monthly fee, custom columns, filters,
    // who may use it, the activity log, and two people clicking at the same moment.
    [Collection(ApiCollection.Name)]
    public class TrackingBoardTests
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public TrackingBoardTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateOnly Today => LessonCalendar.EgyptToday(_fixture.Clock);

        // ---------- Small helpers ----------

        // A group with a lesson every day, so "today" is always a lesson day whatever day the tests run.
        private async Task<GroupDto> CreateDailyGroupAsync(HttpClient staff, int gradeLevel = 1)
        {
            var response = await TestApi.PostAsync(staff, "/api/groups", new SaveGroupRequest
            {
                Name = "Daily " + Guid.NewGuid().ToString("N")[..8],
                GradeLevel = gradeLevel,
                Schedules = Enum.GetValues<DayOfWeek>()
                    .Select(day => new ScheduleDto { DayOfWeek = day, StartTime = new TimeOnly(16, 0), EndTime = new TimeOnly(18, 0) })
                    .ToList(),
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await TestApi.ReadAsync<GroupDto>(response);
        }

        private async Task<BoardDto> GetBoardAsync(HttpClient staff, int groupId, string extraQuery = "", DateOnly? month = null)
        {
            var date = month ?? Today;
            var response = await staff.GetAsync($"/api/board?groupId={groupId}&year={date.Year}&month={date.Month}{extraQuery}");
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Board failed: {(int)response.StatusCode} {body}");
            return JsonSerializer.Deserialize<BoardDto>(body, JsonOptions)!;
        }

        private static Task<HttpResponseMessage> SetAttendanceAsync(HttpClient staff, int studentId, DateOnly date, AttendanceMark? status)
        {
            return staff.PutAsJsonAsync("/api/board/attendance",
                new SetAttendanceRequest { StudentId = studentId, Date = date, Status = status }, JsonOptions);
        }

        private Task<HttpResponseMessage> SetPaidAsync(HttpClient staff, int studentId, bool isPaid, DateOnly? month = null)
        {
            var date = month ?? Today;
            return staff.PutAsJsonAsync("/api/board/payments",
                new SetPaymentRequest { StudentId = studentId, Year = date.Year, Month = date.Month, IsPaid = isPaid }, JsonOptions);
        }

        private static Task<HttpResponseMessage> SetDoneAsync(HttpClient staff, int studentId, int columnId, bool isDone)
        {
            return staff.PutAsJsonAsync("/api/board/marks",
                new SetMarkRequest { StudentId = studentId, ColumnId = columnId, IsDone = isDone }, JsonOptions);
        }

        private static async Task<TrackingColumnDto> CreateColumnAsync(HttpClient staff, string name, int? gradeLevel = null)
        {
            var response = await TestApi.PostAsync(staff, "/api/tracking-columns", new SaveTrackingColumnRequest { Name = name, GradeLevel = gradeLevel });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await TestApi.ReadAsync<TrackingColumnDto>(response);
        }

        private static AttendanceMark? CellOf(BoardDto board, int studentId, DateOnly date)
        {
            var row = board.Rows.Single(r => r.StudentId == studentId);
            return row.Attendance.SingleOrDefault(a => a.Date == date)?.Status;
        }

        // ---------- The board ----------

        [Fact]
        public async Task The_board_shows_the_lesson_dates_of_the_month_and_the_active_students()
        {
            var teacher = await _api.SharedTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await _api.CreateGroupAsync(client); // Saturday and Tuesday
            var mona = await _api.CreateStudentAsync(client, group.Id, fullName: "Mona");
            var adel = await _api.CreateStudentAsync(client, group.Id, fullName: "Adel");
            var suspended = await _api.CreateStudentAsync(client, group.Id, fullName: "Zeinab");
            await client.PutAsJsonAsync($"/api/students/{suspended.Id}/status", new SetActiveRequest { IsActive = false });

            var board = await GetBoardAsync(client, group.Id);

            var expectedDates = LessonCalendar.LessonDatesInMonth(Today.Year, Today.Month, [DayOfWeek.Saturday, DayOfWeek.Tuesday]);
            Assert.Equal(expectedDates, board.LessonDates);
            Assert.All(board.LessonDates, d => Assert.Contains(d.DayOfWeek, new[] { DayOfWeek.Saturday, DayOfWeek.Tuesday }));
            Assert.Equal(Today, board.Today);
            Assert.Equal(group.Name, board.GroupName);

            // Sorted by name; the suspended student is not part of the daily work.
            Assert.Equal(new[] { adel.Id, mona.Id }, board.Rows.Select(r => r.StudentId));
            Assert.Equal(2, board.TotalStudents);
            Assert.All(board.Rows, r => Assert.Empty(r.Attendance));
            Assert.All(board.Rows, r => Assert.False(r.IsPaid));
        }

        [Fact]
        public async Task A_board_for_an_unknown_group_or_a_bad_month_is_refused()
        {
            var teacher = await _api.SharedTeacherAsync();
            var client = _api.TeacherClient(teacher);

            var unknownGroup = await client.GetAsync("/api/board?groupId=999999&year=2026&month=11");
            var monthThirteen = await client.GetAsync("/api/board?groupId=1&year=2026&month=13");

            await TestApi.AssertProblemAsync(unknownGroup, HttpStatusCode.NotFound, "Group.NotFound");
            Assert.Equal(HttpStatusCode.BadRequest, monthThirteen.StatusCode);
        }

        // ---------- Attendance ----------

        [Fact]
        public async Task Attendance_goes_present_late_absent_and_back_to_empty()
        {
            var teacher = await _api.SharedTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await CreateDailyGroupAsync(client);
            var student = await _api.CreateStudentAsync(client, group.Id);

            foreach (var status in new AttendanceMark?[] { AttendanceMark.Present, AttendanceMark.Late, AttendanceMark.Absent, null })
            {
                var response = await SetAttendanceAsync(client, student.Id, Today, status);
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

                var board = await GetBoardAsync(client, group.Id);
                Assert.Equal(status, CellOf(board, student.Id, Today));
            }
        }

        [Fact]
        public async Task Sending_the_same_value_twice_changes_nothing()
        {
            var teacher = await _api.SharedTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await CreateDailyGroupAsync(client);
            var student = await _api.CreateStudentAsync(client, group.Id);

            Assert.Equal(HttpStatusCode.NoContent, (await SetAttendanceAsync(client, student.Id, Today, AttendanceMark.Late)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await SetAttendanceAsync(client, student.Id, Today, AttendanceMark.Late)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await SetPaidAsync(client, student.Id, false)).StatusCode);

            var board = await GetBoardAsync(client, group.Id);
            Assert.Equal(AttendanceMark.Late, Assert.Single(board.Rows.Single().Attendance).Status);
            Assert.False(board.Rows.Single().IsPaid);
        }

        [Fact]
        public async Task Attendance_is_refused_for_a_future_lesson_a_day_without_a_lesson_and_an_unknown_student()
        {
            var teacher = await _api.SharedTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var dailyGroup = await CreateDailyGroupAsync(client);
            var dailyStudent = await _api.CreateStudentAsync(client, dailyGroup.Id);
            var saturdayAndTuesdayGroup = await _api.CreateGroupAsync(client);
            var weeklyStudent = await _api.CreateStudentAsync(client, saturdayAndTuesdayGroup.Id);

            // The most recent day that is neither Saturday nor Tuesday.
            var noLessonDay = Today;
            while (noLessonDay.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Tuesday)
                noLessonDay = noLessonDay.AddDays(-1);

            var tomorrow = await SetAttendanceAsync(client, dailyStudent.Id, Today.AddDays(1), AttendanceMark.Present);
            var noLesson = await SetAttendanceAsync(client, weeklyStudent.Id, noLessonDay, AttendanceMark.Present);
            var unknown = await SetAttendanceAsync(client, 999_999, Today, AttendanceMark.Present);

            await TestApi.AssertProblemAsync(tomorrow, HttpStatusCode.BadRequest, "Board.FutureLesson");
            await TestApi.AssertProblemAsync(noLesson, HttpStatusCode.BadRequest, "Board.NotALessonDay");
            await TestApi.AssertProblemAsync(unknown, HttpStatusCode.NotFound, "Student.NotFound");
        }

        [Fact]
        public async Task Closing_a_lesson_marks_only_the_empty_students_absent()
        {
            var teacher = await _api.SharedTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await CreateDailyGroupAsync(client);
            var came = await _api.CreateStudentAsync(client, group.Id);
            var late = await _api.CreateStudentAsync(client, group.Id);
            var missing1 = await _api.CreateStudentAsync(client, group.Id);
            var missing2 = await _api.CreateStudentAsync(client, group.Id);
            await SetAttendanceAsync(client, came.Id, Today, AttendanceMark.Present);
            await SetAttendanceAsync(client, late.Id, Today, AttendanceMark.Late);

            var close = await TestApi.PostAsync(client, "/api/board/attendance/close-lesson", new CloseLessonRequest { GroupId = group.Id, Date = Today });
            var closeAgain = await TestApi.PostAsync(client, "/api/board/attendance/close-lesson", new CloseLessonRequest { GroupId = group.Id, Date = Today });

            Assert.Equal(2, (await TestApi.ReadAsync<CloseLessonResponse>(close)).MarkedAbsent);
            Assert.Equal(0, (await TestApi.ReadAsync<CloseLessonResponse>(closeAgain)).MarkedAbsent);

            var board = await GetBoardAsync(client, group.Id);
            Assert.Equal(AttendanceMark.Present, CellOf(board, came.Id, Today));
            Assert.Equal(AttendanceMark.Late, CellOf(board, late.Id, Today));
            Assert.Equal(AttendanceMark.Absent, CellOf(board, missing1.Id, Today));
            Assert.Equal(AttendanceMark.Absent, CellOf(board, missing2.Id, Today));

            var future = await TestApi.PostAsync(client, "/api/board/attendance/close-lesson",
                new CloseLessonRequest { GroupId = group.Id, Date = Today.AddDays(1) });
            await TestApi.AssertProblemAsync(future, HttpStatusCode.BadRequest, "Board.FutureLesson");
        }

        [Fact]
        public async Task Attendance_stays_with_the_date_when_the_student_moves_group()
        {
            var teacher = await _api.SharedTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var first = await CreateDailyGroupAsync(client);
            var second = await CreateDailyGroupAsync(client);
            var student = await _api.CreateStudentAsync(client, first.Id);
            await SetAttendanceAsync(client, student.Id, Today, AttendanceMark.Present);

            var move = await client.PutAsJsonAsync($"/api/students/{student.Id}", new UpdateStudentRequest
            {
                FullName = student.FullName,
                GroupId = second.Id,
                ParentName = student.ParentName,
                ParentConsent = true,
            });
            Assert.Equal(HttpStatusCode.OK, move.StatusCode);

            Assert.Empty((await GetBoardAsync(client, first.Id)).Rows);
            Assert.Equal(AttendanceMark.Present, CellOf(await GetBoardAsync(client, second.Id), student.Id, Today));
        }

        // ---------- Monthly fee ----------

        [Fact]
        public async Task Paying_is_per_month_and_can_be_undone()
        {
            var teacher = await _api.SharedTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await CreateDailyGroupAsync(client);
            var student = await _api.CreateStudentAsync(client, group.Id);
            var nextMonth = Today.AddMonths(1);

            Assert.Equal(HttpStatusCode.NoContent, (await SetPaidAsync(client, student.Id, true)).StatusCode);
            Assert.True((await GetBoardAsync(client, group.Id)).Rows.Single().IsPaid);
            Assert.False((await GetBoardAsync(client, group.Id, month: nextMonth)).Rows.Single().IsPaid);

            Assert.Equal(HttpStatusCode.NoContent, (await SetPaidAsync(client, student.Id, false)).StatusCode);
            Assert.False((await GetBoardAsync(client, group.Id)).Rows.Single().IsPaid);

            var unknown = await SetPaidAsync(client, 999_999, true);
            await TestApi.AssertProblemAsync(unknown, HttpStatusCode.NotFound, "Student.NotFound");
        }

        // ---------- Filters ----------

        [Fact]
        public async Task The_quick_filters_find_who_did_not_pay_and_who_was_absent_this_week()
        {
            var teacher = await _api.SharedTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await CreateDailyGroupAsync(client);
            var paidAndCame = await _api.CreateStudentAsync(client, group.Id, fullName: "Ali Paid");
            var unpaidAndAbsent = await _api.CreateStudentAsync(client, group.Id, fullName: "Basma Unpaid");
            var absentLastWeek = await _api.CreateStudentAsync(client, group.Id, fullName: "Karim Earlier");

            await SetPaidAsync(client, paidAndCame.Id, true);
            await SetPaidAsync(client, absentLastWeek.Id, true);
            await SetAttendanceAsync(client, paidAndCame.Id, Today, AttendanceMark.Present);
            await SetAttendanceAsync(client, unpaidAndAbsent.Id, Today, AttendanceMark.Absent);
            // The Friday before this week started.
            await SetAttendanceAsync(client, absentLastWeek.Id, LessonCalendar.WeekStart(Today).AddDays(-1), AttendanceMark.Absent);

            var unpaid = await GetBoardAsync(client, group.Id, "&filter=Unpaid");
            var absent = await GetBoardAsync(client, group.Id, "&filter=AbsentThisWeek");
            var search = await GetBoardAsync(client, group.Id, "&search=karim");

            Assert.Equal(unpaidAndAbsent.Id, Assert.Single(unpaid.Rows).StudentId);
            Assert.Equal(unpaidAndAbsent.Id, Assert.Single(absent.Rows).StudentId);
            Assert.Equal(absentLastWeek.Id, Assert.Single(search.Rows).StudentId);

            // The total always counts the whole group, so the page can say "1 of 3".
            Assert.Equal(3, unpaid.TotalStudents);
        }

        // ---------- Custom columns ----------

        [Fact]
        public async Task Custom_columns_are_ticked_per_student_and_can_filter_the_board()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await CreateDailyGroupAsync(client, gradeLevel: 3);
            var first = await _api.CreateStudentAsync(client, group.Id);
            var second = await _api.CreateStudentAsync(client, group.Id);

            var booklet = await CreateColumnAsync(client, "Paid booklet unit 3", gradeLevel: 3);
            var notes = await CreateColumnAsync(client, "Received review notes");
            var otherGrade = await CreateColumnAsync(client, "Grade 6 booklet", gradeLevel: 6);

            var board = await GetBoardAsync(client, group.Id);
            Assert.Equal(new[] { booklet.Id, notes.Id }, board.Columns.Select(c => c.Id));

            Assert.Equal(HttpStatusCode.NoContent, (await SetDoneAsync(client, first.Id, booklet.Id, true)).StatusCode);

            board = await GetBoardAsync(client, group.Id);
            Assert.Equal(new[] { booklet.Id }, board.Rows.Single(r => r.StudentId == first.Id).DoneColumnIds);
            Assert.Empty(board.Rows.Single(r => r.StudentId == second.Id).DoneColumnIds);

            var notDone = await GetBoardAsync(client, group.Id, $"&filter=NotDone&columnId={booklet.Id}");
            Assert.Equal(second.Id, Assert.Single(notDone.Rows).StudentId);

            var columns = await TestApi.ReadAsync<List<TrackingColumnDto>>(await client.GetAsync("/api/tracking-columns"));
            Assert.Equal(1, columns.Single(c => c.Id == booklet.Id).DoneCount);

            // A column of another grade cannot be ticked for this student.
            var wrongGrade = await SetDoneAsync(client, first.Id, otherGrade.Id, true);
            await TestApi.AssertProblemAsync(wrongGrade, HttpStatusCode.BadRequest, "Board.ColumnGradeMismatch");

            // The NotDone filter needs a column.
            var noColumn = await client.GetAsync($"/api/board?groupId={group.Id}&year={Today.Year}&month={Today.Month}&filter=NotDone");
            await TestApi.AssertProblemAsync(noColumn, HttpStatusCode.BadRequest, "Board.ColumnRequired");
        }

        [Fact]
        public async Task Archiving_a_column_hides_it_frees_its_name_and_keeps_its_ticks()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await CreateDailyGroupAsync(client);
            var student = await _api.CreateStudentAsync(client, group.Id);
            var column = await CreateColumnAsync(client, "Unit 1 booklet");
            await SetDoneAsync(client, student.Id, column.Id, true);

            var duplicate = await TestApi.PostAsync(client, "/api/tracking-columns", new SaveTrackingColumnRequest { Name = "Unit 1 booklet" });
            await TestApi.AssertProblemAsync(duplicate, HttpStatusCode.Conflict, "Board.ColumnNameTaken");

            var archive = await client.PutAsJsonAsync($"/api/tracking-columns/{column.Id}/archive", new SetArchivedRequest { IsArchived = true });
            Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);

            Assert.Empty((await GetBoardAsync(client, group.Id)).Columns);
            var tickArchived = await SetDoneAsync(client, student.Id, column.Id, false);
            await TestApi.AssertProblemAsync(tickArchived, HttpStatusCode.Conflict, "Board.ColumnArchived");

            // The name is free again, so the old column cannot come back while the new one uses it.
            var sameName = await CreateColumnAsync(client, "Unit 1 booklet");
            var restore = await client.PutAsJsonAsync($"/api/tracking-columns/{column.Id}/archive", new SetArchivedRequest { IsArchived = false });
            await TestApi.AssertProblemAsync(restore, HttpStatusCode.Conflict, "Board.ColumnNameTaken");

            var all = await TestApi.ReadAsync<List<TrackingColumnDto>>(await client.GetAsync("/api/tracking-columns?includeArchived=true"));
            var archived = all.Single(c => c.Id == column.Id);
            Assert.True(archived.IsArchived);
            Assert.Equal(1, archived.DoneCount);
            Assert.Contains(all, c => c.Id == sameName.Id && !c.IsArchived);
        }

        // ---------- Who may use the board ----------

        [Fact]
        public async Task An_assistant_uses_the_board_and_every_click_is_in_the_activity_log()
        {
            var teacher = await _api.CreateTeacherAsync();
            var teacherClient = _api.TeacherClient(teacher);
            var (_, session, assistant) = await _api.CreateAssistantAsync(teacher);
            var assistantClient = _api.WithToken(session.AccessToken);
            var group = await CreateDailyGroupAsync(teacherClient);
            var student = await _api.CreateStudentAsync(teacherClient, group.Id);

            Assert.Equal(HttpStatusCode.NoContent, (await SetAttendanceAsync(assistantClient, student.Id, Today, AttendanceMark.Present)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await SetAttendanceAsync(assistantClient, student.Id, Today, AttendanceMark.Late)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await SetPaidAsync(assistantClient, student.Id, true)).StatusCode);
            var column = await CreateColumnAsync(assistantClient, "Review notes");
            Assert.Equal(HttpStatusCode.NoContent, (await SetDoneAsync(assistantClient, student.Id, column.Id, true)).StatusCode);

            var log = await TestApi.ReadAsync<PaginatedResult<AuditLogDto>>(await teacherClient.GetAsync("/api/audit-logs?pageSize=100"));
            var entries = log.Data.Where(e => e.UserId == assistant.Id).ToList();

            Assert.Contains(entries, e => e.EntityName == "AttendanceRecord" && e.Action == "Created");
            Assert.Contains(entries, e => e.EntityName == "AttendanceRecord" && e.Action == "Updated");
            Assert.Contains(entries, e => e.EntityName == "MonthlyPayment" && e.Action == "Created");
            Assert.Contains(entries, e => e.EntityName == "TrackingColumn" && e.Action == "Created");
            Assert.Contains(entries, e => e.EntityName == "TrackingMark" && e.Action == "Created");
            Assert.All(entries, e => Assert.Equal(assistant.FullName, e.UserName));
        }

        [Fact]
        public async Task A_student_cannot_open_or_change_the_board()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await CreateDailyGroupAsync(client);
            var student = await _api.CreateStudentAsync(client, group.Id);
            await _api.SetPasswordAsync(student.PhoneNumber);
            var session = await _api.LoginStudentAsync(student.PhoneNumber, "board-phone");
            var studentClient = _api.WithToken(session.AccessToken);

            var responses = new[]
            {
                await studentClient.GetAsync($"/api/board?groupId={group.Id}&year={Today.Year}&month={Today.Month}"),
                await SetAttendanceAsync(studentClient, student.Id, Today, AttendanceMark.Present),
                await SetPaidAsync(studentClient, student.Id, true),
                await TestApi.PostAsync(studentClient, "/api/board/attendance/close-lesson", new CloseLessonRequest { GroupId = group.Id, Date = Today }),
                await studentClient.GetAsync("/api/tracking-columns"),
                await TestApi.PostAsync(studentClient, "/api/tracking-columns", new SaveTrackingColumnRequest { Name = "Sneaky" }),
            };

            Assert.All(responses, response => Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode));
            Assert.Empty((await GetBoardAsync(client, group.Id)).Rows.Single().Attendance);
        }

        // ---------- Two people at the same moment ----------

        [Fact]
        public async Task Many_clicks_on_the_same_cell_at_the_same_moment_leave_one_clear_value()
        {
            var teacher = await _api.SharedTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await CreateDailyGroupAsync(client);
            var student = await _api.CreateStudentAsync(client, group.Id);
            var column = await CreateColumnAsync(client, "Concurrent " + Guid.NewGuid().ToString("N")[..8]);

            var requests = Enumerable.Range(0, 8).SelectMany(_ => new[]
            {
                SetAttendanceAsync(_api.TeacherClient(teacher), student.Id, Today, AttendanceMark.Present),
                SetPaidAsync(_api.TeacherClient(teacher), student.Id, true),
                SetDoneAsync(_api.TeacherClient(teacher), student.Id, column.Id, true),
            });
            var responses = await Task.WhenAll(requests);

            Assert.All(responses, response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));

            var row = (await GetBoardAsync(client, group.Id)).Rows.Single();
            Assert.Equal(AttendanceMark.Present, Assert.Single(row.Attendance).Status);
            Assert.True(row.IsPaid);
            Assert.Equal(new[] { column.Id }, row.DoneColumnIds);
        }
    }
}
