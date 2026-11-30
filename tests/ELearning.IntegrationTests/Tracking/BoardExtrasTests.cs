using ELearning.IntegrationTests.Infrastructure;
using ELearning.Services.Tracking;
using ELearning.Shared.DTOs.Teaching;
using ELearning.Shared.DTOs.Tracking;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ELearning.IntegrationTests.Tracking
{
    // Owner's decisions D4.1/D4.2 (payment per lesson or per month), D4.6 (make-up lessons), D2.4/D4.5 (QR cards).
    [Collection(ApiCollection.Name)]
    public class BoardExtrasTests
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public BoardExtrasTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateOnly Today => LessonCalendar.EgyptToday(_fixture.Clock);

        private async Task<GroupDto> DailyGroupAsync(HttpClient staff, int gradeLevel = 1)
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

        private async Task<BoardDto> BoardAsync(HttpClient staff, int groupId, DateOnly? month = null, string extra = "")
        {
            var date = month ?? Today;
            var response = await staff.GetAsync($"/api/board?groupId={groupId}&year={date.Year}&month={date.Month}{extra}");
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.OK, body);
            return JsonSerializer.Deserialize<BoardDto>(body, JsonOptions)!;
        }

        private static Task<HttpResponseMessage> SetAttendanceAsync(HttpClient staff, int studentId, DateOnly date, AttendanceMark? status)
        {
            return staff.PutAsJsonAsync("/api/board/attendance", new SetAttendanceRequest { StudentId = studentId, Date = date, Status = status }, JsonOptions);
        }

        private static AttendanceMark? Cell(BoardDto board, int studentId, DateOnly date)
        {
            return board.Rows.Single(r => r.StudentId == studentId).Attendance.SingleOrDefault(a => a.Date == date)?.Status;
        }

        // ---------- Payment per lesson or per month ----------

        [Fact]
        public async Task The_teacher_chooses_per_lesson_payments_and_the_board_follows()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var (_, assistantSession, _) = await _api.CreateAssistantAsync(teacher);

            // Not chosen yet: the website asks; the board works per month meanwhile.
            var settings = await TestApi.ReadAsync<TeacherSettingsDto>(await client.GetAsync("/api/settings"));
            Assert.Null(settings.PaymentMode);

            // Only the teacher chooses.
            var byAssistant = await _api.WithToken(assistantSession.AccessToken).PutAsJsonAsync("/api/settings/payment-mode", new SetPaymentModeRequest { PaymentMode = "PerLesson" });
            Assert.Equal(HttpStatusCode.Forbidden, byAssistant.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/settings/payment-mode", new SetPaymentModeRequest { PaymentMode = "PerLesson" })).StatusCode);

            var group = await DailyGroupAsync(client);
            var paid = await _api.CreateStudentAsync(client, group.Id, fullName: "Paid student");
            var unpaid = await _api.CreateStudentAsync(client, group.Id, fullName: "Unpaid student");
            await SetAttendanceAsync(client, paid.Id, Today, AttendanceMark.Present);
            await SetAttendanceAsync(client, unpaid.Id, Today, AttendanceMark.Present);

            var lessonPayment = await client.PutAsJsonAsync("/api/board/lesson-payments", new SetLessonPaymentRequest { StudentId = paid.Id, Date = Today, IsPaid = true }, JsonOptions);
            Assert.Equal(HttpStatusCode.NoContent, lessonPayment.StatusCode);

            var board = await BoardAsync(client, group.Id);
            Assert.Equal("PerLesson", board.PaymentMode);
            Assert.Equal(new[] { Today }, board.Rows.Single(r => r.StudentId == paid.Id).PaidLessonDates);

            // "Who did not pay" = attended a lesson that is not paid.
            var unpaidFilter = await BoardAsync(client, group.Id, extra: "&filter=Unpaid");
            Assert.Equal(unpaid.Id, Assert.Single(unpaidFilter.Rows).StudentId);

            // A monthly tick does not belong to a per-lesson teacher.
            var monthly = await client.PutAsJsonAsync("/api/board/payments", new SetPaymentRequest { StudentId = paid.Id, Year = Today.Year, Month = Today.Month, IsPaid = true });
            await TestApi.AssertProblemAsync(monthly, HttpStatusCode.Conflict, "Board.WrongPaymentMode");
        }

        [Fact]
        public async Task A_per_month_teacher_cannot_tick_single_lessons()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            await client.PutAsJsonAsync("/api/settings/payment-mode", new SetPaymentModeRequest { PaymentMode = "PerMonth" });
            var group = await DailyGroupAsync(client);
            var student = await _api.CreateStudentAsync(client, group.Id);

            var lessonPayment = await client.PutAsJsonAsync("/api/board/lesson-payments", new SetLessonPaymentRequest { StudentId = student.Id, Date = Today, IsPaid = true }, JsonOptions);

            await TestApi.AssertProblemAsync(lessonPayment, HttpStatusCode.Conflict, "Board.WrongPaymentMode");
        }

        // ---------- Make-up lessons ----------

        [Fact]
        public async Task A_make_up_in_another_group_turns_the_absence_into_made_up_and_can_be_removed()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var ownGroup = await DailyGroupAsync(client);
            var hostGroup = await DailyGroupAsync(client);
            var student = await _api.CreateStudentAsync(client, ownGroup.Id, fullName: "Visiting student");
            var missed = Today.AddDays(-1);
            await SetAttendanceAsync(client, student.Id, missed, AttendanceMark.Absent);

            // The assistant searches the host group's same-grade students from other groups.
            var candidates = await TestApi.ReadAsync<List<MakeUpCandidateDto>>(await client.GetAsync($"/api/board/make-up-candidates?groupId={hostGroup.Id}&search=visiting"));
            Assert.Equal(student.Id, Assert.Single(candidates).StudentId);

            var add = await TestApi.PostAsync(client, "/api/board/make-ups", new MakeUpRequest { StudentId = student.Id, HostGroupId = hostGroup.Id, Date = Today, ForDate = missed });
            Assert.Equal(HttpStatusCode.NoContent, add.StatusCode);

            var hostBoard = await BoardAsync(client, hostGroup.Id);
            var guest = Assert.Single(hostBoard.Guests);
            Assert.Equal(student.Id, guest.StudentId);
            Assert.Equal(missed, guest.ForDate);
            Assert.Equal(AttendanceMark.MadeUp, Cell(await BoardAsync(client, ownGroup.Id, missed), student.Id, missed));

            // A made-up day is not "absent this week", and it is not changed by a normal click.
            var absentFilter = await BoardAsync(client, ownGroup.Id, extra: "&filter=AbsentThisWeek");
            Assert.DoesNotContain(absentFilter.Rows, r => r.StudentId == student.Id);
            await TestApi.AssertProblemAsync(await SetAttendanceAsync(client, student.Id, missed, AttendanceMark.Present), HttpStatusCode.Conflict, "Board.MakeUpRecord");

            // Removing the make-up brings the absence back.
            var remove = await client.DeleteAsync($"/api/board/make-ups?studentId={student.Id}&date={Today:yyyy-MM-dd}");
            Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
            Assert.Equal(AttendanceMark.Absent, Cell(await BoardAsync(client, ownGroup.Id, missed), student.Id, missed));
            Assert.Empty((await BoardAsync(client, hostGroup.Id)).Guests);
        }

        [Fact]
        public async Task A_make_up_is_only_in_another_group_of_the_same_grade()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var ownGroup = await DailyGroupAsync(client, gradeLevel: 1);
            var otherGrade = await DailyGroupAsync(client, gradeLevel: 2);
            var student = await _api.CreateStudentAsync(client, ownGroup.Id);

            var sameGroup = await TestApi.PostAsync(client, "/api/board/make-ups", new MakeUpRequest { StudentId = student.Id, HostGroupId = ownGroup.Id, Date = Today, ForDate = Today.AddDays(-1) });
            var wrongGrade = await TestApi.PostAsync(client, "/api/board/make-ups", new MakeUpRequest { StudentId = student.Id, HostGroupId = otherGrade.Id, Date = Today, ForDate = Today.AddDays(-1) });

            await TestApi.AssertProblemAsync(sameGroup, HttpStatusCode.BadRequest, "Board.MakeUpSameGroup");
            await TestApi.AssertProblemAsync(wrongGrade, HttpStatusCode.BadRequest, "Student.GroupGradeMismatch");
        }

        // ---------- QR cards ----------

        [Fact]
        public async Task Scanning_a_card_marks_the_student_present_once()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await DailyGroupAsync(client);
            var otherGroup = await DailyGroupAsync(client);
            var student = await _api.CreateStudentAsync(client, group.Id, fullName: "Card owner");

            var cards = await TestApi.ReadAsync<List<StudentCardDto>>(await client.GetAsync($"/api/board/cards?groupId={group.Id}"));
            var card = Assert.Single(cards);
            Assert.Equal(12, card.CardCode.Length);

            // The same code every time the cards are printed.
            var again = await TestApi.ReadAsync<List<StudentCardDto>>(await client.GetAsync($"/api/board/cards?groupId={group.Id}"));
            Assert.Equal(card.CardCode, again.Single().CardCode);

            var scan = await TestApi.ReadAsync<ScanResultDto>(await TestApi.PostAsync(client, "/api/board/scan", new ScanCardRequest { GroupId = group.Id, CardCode = card.CardCode.ToLowerInvariant() }));
            Assert.Equal("Card owner", scan.FullName);
            Assert.Equal(AttendanceMark.Present, scan.Status);
            Assert.False(scan.AlreadyMarked);
            Assert.Equal(AttendanceMark.Present, Cell(await BoardAsync(client, group.Id), student.Id, Today));

            var second = await TestApi.ReadAsync<ScanResultDto>(await TestApi.PostAsync(client, "/api/board/scan", new ScanCardRequest { GroupId = group.Id, CardCode = card.CardCode }));
            Assert.True(second.AlreadyMarked);

            var wrongGroup = await TestApi.PostAsync(client, "/api/board/scan", new ScanCardRequest { GroupId = otherGroup.Id, CardCode = card.CardCode });
            await TestApi.AssertProblemAsync(wrongGroup, HttpStatusCode.Conflict, "Board.CardOtherGroup");
            var unknown = await TestApi.PostAsync(client, "/api/board/scan", new ScanCardRequest { GroupId = group.Id, CardCode = "NOT-A-CARD" });
            await TestApi.AssertProblemAsync(unknown, HttpStatusCode.NotFound, "Board.CardNotFound");
        }
    }
}
