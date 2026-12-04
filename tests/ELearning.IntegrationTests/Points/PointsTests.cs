using ELearning.IntegrationTests.Infrastructure;
using ELearning.Services.Tracking;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Codes;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.DTOs.Points;
using ELearning.Shared.DTOs.Teaching;
using ELearning.Shared.DTOs.Tracking;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ELearning.IntegrationTests.Points
{
    // Module 7 (docs/14): points, leaderboards (top 10 of the year, top 3 per group, the student's own place) and analytics.
    [Collection(ApiCollection.Name)]
    public class PointsTests
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public PointsTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateTime Now => _fixture.Clock.GetUtcNow().UtcDateTime;
        private DateOnly Today => LessonCalendar.EgyptToday(_fixture.Clock);

        private static async Task<GroupDto> DailyGroupAsync(HttpClient staff, string name, int gradeLevel = 1)
        {
            var response = await TestApi.PostAsync(staff, "/api/groups", new SaveGroupRequest
            {
                Name = name + " " + Guid.NewGuid().ToString("N")[..4],
                GradeLevel = gradeLevel,
                Schedules = Enum.GetValues<DayOfWeek>().Select(day => new ScheduleDto { DayOfWeek = day, StartTime = new TimeOnly(16, 0), EndTime = new TimeOnly(18, 0) }).ToList(),
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await TestApi.ReadAsync<GroupDto>(response);
        }

        private async Task<(StudentDto Student, HttpClient Client)> StudentAsync(CreatedTeacher teacher, HttpClient staff, int groupId, string name)
        {
            var student = await _api.CreateStudentAsync(staff, groupId, fullName: name);
            await _api.SetPasswordAsync(student.PhoneNumber);
            var login = await _api.LoginStudentAsync(student.PhoneNumber, "phone-" + student.Id);
            if (login.ActiveMembership is null)
            {
                login = await TestApi.ReadAsync<SessionDto>(await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh", new RefreshRequest
                {
                    RefreshToken = login.RefreshToken, DeviceId = "phone-" + student.Id, TenantId = teacher.Tenant.Id,
                }));
            }
            var client = _api.WithToken(login.AccessToken);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.RedeemAsync(client, await _api.NewCodeAsync(CodeKind.FreeWeek))).StatusCode);
            return (student, client);
        }

        private async Task AttendAsync(HttpClient staff, int studentId, AttendanceMark mark)
        {
            var response = await staff.PutAsJsonAsync("/api/board/attendance", new SetAttendanceRequest { StudentId = studentId, Date = Today, Status = mark }, JsonOptions);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }

        // An exam with two true/false questions worth 5 each; each student answers "right" for some of them.
        private async Task TakeExamAsync(HttpClient staff, int chapterId, List<int> groupIds, params (HttpClient Client, int Right)[] students)
        {
            var ids = new List<int>();
            for (var index = 1; index <= 2; index++)
            {
                ids.Add((await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(staff, "/api/questions", new SaveQuestionRequest
                {
                    ChapterId = chapterId, Type = QuestionKind.TrueFalse, Difficulty = Difficulty.Easy, Text = $"عبارة {index} {Guid.NewGuid():N}", CorrectAnswer = true, Points = 5,
                }))).Id);
            }
            var exam = await TestApi.ReadAsync<ExamDto>(await TestApi.PostAsync(staff, "/api/exams", new CreateExamRequest
            {
                Title = "امتحان النقاط", GroupIds = groupIds, Timing = ExamTimingKind.Window, StartsAt = Now.AddMinutes(-30), EndsAt = Now.AddHours(1), DurationMinutes = 20,
                Questions = ids.Select(id => new ExamQuestionInput { QuestionId = id }).ToList(),
            }));
            foreach (var (client, right) in students)
            {
                var session = await TestApi.ReadAsync<ExamSessionDto>(await client.PostAsync($"/api/my/exams/{exam.Id}/start", null));
                for (var index = 0; index < ids.Count; index++)
                    await client.PutAsJsonAsync($"/api/my/exams/attempts/{session.AttemptId}/answers/{ids[index]}", new SaveAnswerRequest { TrueFalse = index < right });
                await client.PostAsync($"/api/my/exams/attempts/{session.AttemptId}/submit", null);
            }
            var results = await TestApi.ReadAsync<ExamResultsDto>(await staff.GetAsync($"/api/exams/{exam.Id}/results"));
            foreach (var row in results.Rows.Where(r => r.AttemptId is not null))
                Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/api/exams/attempts/{row.AttemptId}/approve", null)).StatusCode);
        }

        [Fact]
        public async Task The_leaderboard_shows_the_top_of_the_year_the_top_three_of_each_group_and_the_students_own_place()
        {
            var teacher = await _api.CreateTeacherAsync();
            var staff = _api.TeacherClient(teacher);
            var groupA = await DailyGroupAsync(staff, "المجموعة أ");
            var groupB = await DailyGroupAsync(staff, "المجموعة ب");
            var otherYear = await DailyGroupAsync(staff, "تانية", gradeLevel: 2);
            var chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(staff, "/api/chapters", new CreateChapterRequest { Name = "نقاط", GradeLevel = 1 }));

            var (amal, amalClient) = await StudentAsync(teacher, staff, groupA.Id, "Amal Top");
            var (badr, badrClient) = await StudentAsync(teacher, staff, groupA.Id, "Badr Second");
            var (_, carmaClient) = await StudentAsync(teacher, staff, groupA.Id, "Carma Third");
            var (dina, _) = await StudentAsync(teacher, staff, groupA.Id, "Dina Fourth");
            var (essam, _) = await StudentAsync(teacher, staff, groupB.Id, "Essam GroupB");
            var (hidden, hiddenClient) = await StudentAsync(teacher, staff, groupA.Id, "Hoda Hidden");
            var (_, otherClient) = await StudentAsync(teacher, staff, otherYear.Id, "Other Year");

            var hide = await staff.PutAsJsonAsync($"/api/students/{hidden.Id}", new UpdateStudentRequest { FullName = "Hoda Hidden", GroupId = groupA.Id, ParentName = "Parent", ParentConsent = true, HideFromHonorBoard = true });
            Assert.True(hide.IsSuccessStatusCode, await hide.Content.ReadAsStringAsync());

            // Attendance today: 1 point each; Dina absent (0).
            await AttendAsync(staff, amal.Id, AttendanceMark.Present);
            await AttendAsync(staff, badr.Id, AttendanceMark.Late);
            await AttendAsync(staff, dina.Id, AttendanceMark.Absent);
            await AttendAsync(staff, essam.Id, AttendanceMark.Present);
            await AttendAsync(staff, hidden.Id, AttendanceMark.Present);

            // Exam out of 10 points: Amal 10/10 → 10, Badr 5/10 → 5, Carma 5/10 → 5, Hoda 10/10 → 10.
            await TakeExamAsync(staff, chapter.Id, [groupA.Id, groupB.Id], (amalClient, 2), (badrClient, 1), (carmaClient, 1), (hiddenClient, 2));

            var board = await TestApi.ReadAsync<LeaderboardDto>(await staff.GetAsync("/api/points/leaderboard?gradeLevel=1&period=month"));
            Assert.Equal("Month", board.Period);
            Assert.Equal(new DateOnly(Today.Year, Today.Month, 1), board.From);
            Assert.DoesNotContain(board.Top, e => e.StudentName == "Hoda Hidden");
            Assert.DoesNotContain(board.Top, e => e.StudentName == "Other Year");
            Assert.Equal(("Amal Top", 1, 11m), (board.Top[0].StudentName, board.Top[0].Rank, board.Top[0].Points));
            Assert.Equal(6m, board.Top.Single(e => e.StudentName == "Badr Second").Points);
            Assert.Equal(5m, board.Top.Single(e => e.StudentName == "Carma Third").Points);
            Assert.Equal(1m, board.Top.Single(e => e.StudentName == "Essam GroupB").Points);
            Assert.Equal(0m, board.Top.Single(e => e.StudentName == "Dina Fourth").Points);

            var a = board.Groups.Single(g => g.GroupId == groupA.Id);
            Assert.Equal(["Amal Top", "Badr Second", "Carma Third"], a.Top.Select(e => e.StudentName));
            Assert.Equal("Essam GroupB", Assert.Single(board.Groups.Single(g => g.GroupId == groupB.Id).Top).StudentName);

            // The student sees the same lists and their own place.
            var mine = await TestApi.ReadAsync<LeaderboardDto>(await badrClient.GetAsync("/api/my/points"));
            Assert.Equal(2, mine.Me!.Rank);
            Assert.Equal(5, mine.Me.Of);
            Assert.Equal(2, mine.Me.GroupRank);
            Assert.Equal(4, mine.Me.GroupOf);
            Assert.Equal(6m, mine.Me.Points);
            // A hidden student is left out of the lists but still sees their own place.
            var hiddenView = await TestApi.ReadAsync<LeaderboardDto>(await hiddenClient.GetAsync("/api/my/points?period=term"));
            Assert.Equal("Term", hiddenView.Period);
            Assert.Equal(1, hiddenView.Me!.Rank);
            // Another year's student sees their own year only.
            Assert.Equal(2, (await TestApi.ReadAsync<LeaderboardDto>(await otherClient.GetAsync("/api/my/points"))).GradeLevel);
        }

        [Fact]
        public async Task The_teacher_changes_the_values_and_points_follow()
        {
            var teacher = await _api.CreateTeacherAsync();
            var staff = _api.TeacherClient(teacher);
            var group = await DailyGroupAsync(staff, "قيم");
            var student = await _api.CreateStudentAsync(staff, group.Id, fullName: "Value Student");
            await AttendAsync(staff, student.Id, AttendanceMark.Present);

            var settings = await TestApi.ReadAsync<PointsSettingsDto>(await staff.GetAsync("/api/points/settings"));
            Assert.Equal((1, 2, 3, 10), (settings.AttendancePoints, settings.HomeworkOnTimePoints, settings.HomeworkMarkPoints, settings.ExamMarkPoints));
            Assert.Equal((2, 2, 50), (settings.FollowUpAbsencesInARow, settings.FollowUpMissedHomeworks, settings.FollowUpGradePercent));

            settings.AttendancePoints = 4;
            Assert.Equal(HttpStatusCode.OK, (await staff.PutAsJsonAsync("/api/points/settings", settings)).StatusCode);
            var board = await TestApi.ReadAsync<LeaderboardDto>(await staff.GetAsync("/api/points/leaderboard?gradeLevel=1"));
            Assert.Equal(4m, board.Top.Single(e => e.StudentName == "Value Student").Points);

            settings.AttendancePoints = 500;
            Assert.Equal(HttpStatusCode.BadRequest, (await staff.PutAsJsonAsync("/api/points/settings", settings)).StatusCode);
            var (_, session, _) = await _api.CreateAssistantAsync(teacher);
            Assert.Equal(HttpStatusCode.Forbidden, (await _api.WithToken(session.AccessToken).PutAsJsonAsync("/api/points/settings", settings)).StatusCode);
        }

        [Fact]
        public async Task Analytics_show_attendance_money_grades_and_students_needing_follow_up_to_the_teacher_only()
        {
            var teacher = await _api.CreateTeacherAsync();
            var staff = _api.TeacherClient(teacher);
            var group = await DailyGroupAsync(staff, "إحصائيات");
            var chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(staff, "/api/chapters", new CreateChapterRequest { Name = "إحصاء", GradeLevel = 1 }));
            var (good, goodClient) = await StudentAsync(teacher, staff, group.Id, "Good Student");
            var (weak, weakClient) = await StudentAsync(teacher, staff, group.Id, "Weak Student");
            var (third, thirdClient) = await StudentAsync(teacher, staff, group.Id, "Third Student");

            await AttendAsync(staff, good.Id, AttendanceMark.Present);
            await AttendAsync(staff, weak.Id, AttendanceMark.Absent);
            await AttendAsync(staff, third.Id, AttendanceMark.Present);
            await staff.PutAsJsonAsync("/api/settings/payment-mode", new SetPaymentModeRequest { PaymentMode = "PerMonth" });
            var paid = await staff.PutAsJsonAsync("/api/board/payments", new SetPaymentRequest { StudentId = good.Id, Year = Today.Year, Month = Today.Month, IsPaid = true }, JsonOptions);
            Assert.True(paid.IsSuccessStatusCode, await paid.Content.ReadAsStringAsync());

            // Two exams: the weak student gets 0 in both (under 50%).
            await TakeExamAsync(staff, chapter.Id, [group.Id], (goodClient, 2), (weakClient, 0), (thirdClient, 1));
            await TakeExamAsync(staff, chapter.Id, [group.Id], (goodClient, 2), (weakClient, 0), (thirdClient, 2));

            var analytics = await TestApi.ReadAsync<AnalyticsDto>(await staff.GetAsync("/api/analytics"));
            var attendance = analytics.Attendance.Single(g => g.GroupId == group.Id);
            Assert.Equal((2, 1, 67), (attendance.Present, attendance.Absent, attendance.Rate));
            Assert.Equal("Weak Student", analytics.MostAbsent.Single(s => s.GroupName == group.Name).StudentName);

            var money = analytics.Money.Single(g => g.GroupId == group.Id);
            Assert.Equal((3, 1, 2), (money.Students, money.Paid, money.Unpaid));
            Assert.Contains(analytics.Unpaid, s => s.StudentName == "Weak Student");
            Assert.DoesNotContain(analytics.Unpaid, s => s.StudentName == "Good Student");

            var grades = analytics.Grades.Single(g => g.GroupId == group.Id);
            Assert.Equal(58, grades.ExamAverage); // (100 + 0 + 50 + 100 + 0 + 100) / 6
            Assert.NotEmpty(analytics.WeakQuestions);
            Assert.Contains(analytics.WeakTopics, t => t.Name == "إحصاء");

            var followUp = Assert.Single(analytics.FollowUp, f => f.StudentName == "Weak Student");
            Assert.True(followUp.GradesDropped);
            Assert.DoesNotContain(analytics.FollowUp, f => f.StudentName == "Good Student");

            // Money is the teacher's: an assistant and a student cannot open analytics.
            var (_, session, _) = await _api.CreateAssistantAsync(teacher);
            Assert.Equal(HttpStatusCode.Forbidden, (await _api.WithToken(session.AccessToken).GetAsync("/api/analytics")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await goodClient.GetAsync("/api/analytics")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await staff.GetAsync("/api/analytics?month=dec")).StatusCode);
        }
    }
}
