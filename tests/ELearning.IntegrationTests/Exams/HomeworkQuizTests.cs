using ELearning.IntegrationTests.Infrastructure;
using ELearning.Services.Tracking;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Codes;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.DTOs.Teaching;
using ELearning.Shared.DTOs.Tracking;
using System.Net;
using System.Net.Http.Json;

namespace ELearning.IntegrationTests.Exams
{
    // Module 5, phase 2b (docs/12: E7, E13, E14): the quiz after the homework and its lock,
    // a new deadline for one student, and homework on the monthly board.
    // Groups have a lesson every day 00:00–00:01 (Cairo): yesterday's homework is closed, today's is open.
    [Collection(ApiCollection.Name)]
    public class HomeworkQuizTests
    {
        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public HomeworkQuizTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateOnly Today => LessonCalendar.EgyptToday(_fixture.Clock);

        private sealed record Setup(CreatedTeacher Teacher, HttpClient TeacherClient, GroupDto Group, int WrittenId, List<int> QuizPool);

        private async Task<Setup> SetupAsync()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await TestApi.ReadAsync<GroupDto>(await TestApi.PostAsync(client, "/api/groups", new SaveGroupRequest
            {
                Name = "Every day " + Guid.NewGuid().ToString("N")[..6],
                GradeLevel = 1,
                Schedules = Enum.GetValues<DayOfWeek>().Select(day => new ScheduleDto { DayOfWeek = day, StartTime = new TimeOnly(0, 0), EndTime = new TimeOnly(0, 1) }).ToList(),
            }));
            var chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(client, "/api/chapters", new CreateChapterRequest { Name = "الكهربية", GradeLevel = 1 }));

            async Task<int> AddAsync(SaveQuestionRequest question)
            {
                question.ChapterId = chapter.Id;
                return (await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(client, "/api/questions", question))).Id;
            }

            var written = await AddAsync(new SaveQuestionRequest { Type = QuestionKind.Written, Difficulty = Difficulty.Medium, Text = "اشرح قانون أوم", Points = 5 });
            var pool = new List<int>();
            for (var i = 1; i <= 3; i++)
            {
                pool.Add(await AddAsync(new SaveQuestionRequest
                {
                    Type = QuestionKind.MultipleChoice, Difficulty = Difficulty.Easy, Text = $"سؤال كويز {i}",
                    Choices = [new() { Text = "أ", IsCorrect = true }, new() { Text = "ب" }],
                }));
            }
            pool.Add(await AddAsync(new SaveQuestionRequest { Type = QuestionKind.TrueFalse, Difficulty = Difficulty.Easy, Text = "صح ولا غلط", CorrectAnswer = true }));
            return new Setup(teacher, client, group, written, pool);
        }

        private static async Task<HomeworkDetailDto> HomeworkAsync(Setup setup, DateOnly lessonDate, int quizQuestions = 2, int passPercent = 100, int attempts = 2)
        {
            var response = await TestApi.PostAsync(setup.TeacherClient, "/api/homework", new CreateHomeworkRequest
            {
                Title = "واجب " + lessonDate,
                LessonDate = lessonDate,
                GroupIds = [setup.Group.Id],
                CloseHoursBefore = 0,
                QuestionIds = [setup.WrittenId],
                QuizQuestionCount = quizQuestions,
                QuizPassPercent = passPercent,
                QuizMaxAttempts = attempts,
            });
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return await TestApi.ReadAsync<HomeworkDetailDto>(response);
        }

        private async Task<(StudentDto Student, HttpClient Client)> StudentAsync(Setup setup)
        {
            var student = await _api.CreateStudentAsync(setup.TeacherClient, setup.Group.Id);
            await _api.SetPasswordAsync(student.PhoneNumber);
            var session = await _api.LoginStudentAsync(student.PhoneNumber, "phone-" + student.Id);
            if (session.ActiveMembership is null)
            {
                session = await TestApi.ReadAsync<SessionDto>(await TestApi.PostAsync(_api.Anonymous(), "/api/auth/refresh", new RefreshRequest
                {
                    RefreshToken = session.RefreshToken, DeviceId = "phone-" + student.Id, TenantId = setup.Teacher.Tenant.Id,
                }));
            }
            var client = _api.WithToken(session.AccessToken);
            Assert.Equal(HttpStatusCode.OK, (await TestApi.RedeemAsync(client, await _api.NewCodeAsync(CodeKind.FreeWeek))).StatusCode);
            return (student, client);
        }

        private static async Task HandInAsync(HttpClient student, int targetId)
        {
            var response = await student.PostAsync($"/api/my/homework/{targetId}/submit", null);
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        }

        // Answers every quiz question right or wrong (all pool questions have "أ" or "true" as the right answer).
        private static async Task<QuizResultDto> FinishQuizAsync(HttpClient student, int targetId, QuizDto quiz, bool right)
        {
            var answers = quiz.Questions.Select(q => q.Type == QuestionKind.TrueFalse
                ? new QuizAnswerDto { QuestionId = q.QuestionId, TrueFalse = right }
                : new QuizAnswerDto { QuestionId = q.QuestionId, ChoiceNumber = right ? 1 : 2 }).ToList();
            var response = await TestApi.PostAsync(student, $"/api/my/homework/{targetId}/quiz/{quiz.AttemptId}/finish", new FinishQuizRequest { Answers = answers });
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return await TestApi.ReadAsync<QuizResultDto>(response);
        }

        // ---------- Making a homework with a quiz ----------

        [Fact]
        public async Task A_quiz_needs_enough_multiple_choice_or_true_false_questions_in_the_chapters()
        {
            var setup = await SetupAsync();

            var response = await TestApi.PostAsync(setup.TeacherClient, "/api/homework", new CreateHomeworkRequest
            {
                Title = "واجب كبير", LessonDate = Today, GroupIds = [setup.Group.Id], QuestionIds = [setup.WrittenId], QuizQuestionCount = 5,
            });

            await TestApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Homework.QuizNotEnoughQuestions");
        }

        // ---------- The quiz ----------

        [Fact]
        public async Task The_quiz_opens_after_handing_in_hides_the_answers_and_counts_the_tries()
        {
            var setup = await SetupAsync();
            var targetId = (await HomeworkAsync(setup, Today, attempts: 2)).Targets[0].TargetId;
            var (_, client) = await StudentAsync(setup);

            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/my/homework/{targetId}/quiz", null), HttpStatusCode.Conflict, "Homework.QuizAfterHandIn");
            await HandInAsync(client, targetId);

            var first = await TestApi.ReadAsync<QuizDto>(await client.PostAsync($"/api/my/homework/{targetId}/quiz", null));
            Assert.Equal(2, first.Questions.Count);
            Assert.All(first.Questions, q => { Assert.Null(q.CorrectChoiceNumber); Assert.Null(q.CorrectAnswer); Assert.Contains(q.QuestionId, setup.QuizPool); });

            // Starting again before finishing gives the same try with the same questions.
            var again = await TestApi.ReadAsync<QuizDto>(await client.PostAsync($"/api/my/homework/{targetId}/quiz", null));
            Assert.Equal(first.AttemptId, again.AttemptId);
            Assert.Equal(first.Questions.Select(q => q.QuestionId), again.Questions.Select(q => q.QuestionId));

            var failed = await FinishQuizAsync(client, targetId, first, right: false);
            Assert.False(failed.Passed);
            Assert.Equal(0, failed.Score);
            Assert.Equal(1, failed.AttemptsLeft);
            Assert.All(failed.Questions, q => Assert.False(q.IsCorrect));
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(client, $"/api/my/homework/{targetId}/quiz/{first.AttemptId}/finish", new FinishQuizRequest()), HttpStatusCode.Conflict, "Homework.QuizAttemptFinished");

            // The second try prefers questions not seen in the first one (the pool has 4).
            var second = await TestApi.ReadAsync<QuizDto>(await client.PostAsync($"/api/my/homework/{targetId}/quiz", null));
            Assert.Empty(second.Questions.Select(q => q.QuestionId).Intersect(first.Questions.Select(q => q.QuestionId)));
            await FinishQuizAsync(client, targetId, second, right: false);

            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/my/homework/{targetId}/quiz", null), HttpStatusCode.Conflict, "Homework.QuizNoTriesLeft");
            var status = await TestApi.ReadAsync<MyHomeworkDto>(await client.GetAsync($"/api/my/homework/{targetId}"));
            Assert.False(status.Quiz!.CanTry);
            Assert.Equal(2, status.Quiz.AttemptsUsed);

            // The teacher starts the tries over.
            var rows = await TestApi.ReadAsync<TargetSubmissionsDto>(await setup.TeacherClient.GetAsync($"/api/homework/targets/{targetId}/submissions"));
            var row = rows.Rows.Single(r => r.SubmissionId is not null);
            Assert.False(row.QuizPassed);
            Assert.Equal(2, row.QuizAttempts);
            Assert.Equal(HttpStatusCode.OK, (await setup.TeacherClient.PostAsync($"/api/homework/submissions/{row.SubmissionId}/quiz/reset", null)).StatusCode);

            var fresh = await TestApi.ReadAsync<QuizDto>(await client.PostAsync($"/api/my/homework/{targetId}/quiz", null));
            var passed = await FinishQuizAsync(client, targetId, fresh, right: true);
            Assert.True(passed.Passed);
            Assert.Equal(2, passed.Score);
            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/my/homework/{targetId}/quiz", null), HttpStatusCode.Conflict, "Homework.QuizAlreadyPassed");
        }

        // ---------- The lock, and a new deadline ----------

        [Fact]
        public async Task Failing_the_quiz_locks_the_next_homework_until_the_student_passes()
        {
            var setup = await SetupAsync();
            var yesterday = (await HomeworkAsync(setup, Today.AddDays(-1))).Targets[0].TargetId;
            var today = (await HomeworkAsync(setup, Today)).Targets[0].TargetId;
            var (student, client) = await StudentAsync(setup);

            // Yesterday's homework is closed; the teacher gives this student 24 more hours.
            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/my/homework/{yesterday}/submit", null), HttpStatusCode.Conflict, "Homework.Closed");
            var reopened = await TestApi.ReadAsync<TargetSubmissionsDto>(await TestApi.PostAsync(setup.TeacherClient, $"/api/homework/targets/{yesterday}/students/{student.Id}/reopen", new ReopenRequest { Hours = 24 }));
            Assert.NotNull(reopened.Rows.Single(r => r.StudentId == student.Id).ExtendedUntil);
            Assert.Equal(StudentHomeworkState.Open, reopened.Rows.Single(r => r.StudentId == student.Id).State);
            await HandInAsync(client, yesterday);

            // Handed in but the quiz is not passed: today's homework waits.
            var locked = await TestApi.ReadAsync<MyHomeworkDto>(await client.GetAsync($"/api/my/homework/{today}"));
            Assert.False(locked.CanAnswer);
            Assert.Equal(yesterday, locked.LockedBy!.TargetId);
            await TestApi.AssertProblemAsync(await client.PutAsJsonAsync($"/api/my/homework/{today}/answers/{setup.WrittenId}", new SaveAnswerRequest { Text = "x" }), HttpStatusCode.Conflict, "Homework.LockedByQuiz");
            var list = await TestApi.ReadAsync<List<MyHomeworkItemDto>>(await client.GetAsync("/api/my/homework"));
            Assert.Equal(yesterday, list.Single(h => h.TargetId == today).LockedBy!.TargetId);

            var quiz = await TestApi.ReadAsync<QuizDto>(await client.PostAsync($"/api/my/homework/{yesterday}/quiz", null));
            Assert.False((await FinishQuizAsync(client, yesterday, quiz, right: false)).Passed);
            Assert.False((await TestApi.ReadAsync<MyHomeworkDto>(await client.GetAsync($"/api/my/homework/{today}"))).CanAnswer);

            var retry = await TestApi.ReadAsync<QuizDto>(await client.PostAsync($"/api/my/homework/{yesterday}/quiz", null));
            Assert.True((await FinishQuizAsync(client, yesterday, retry, right: true)).Passed);

            var unlocked = await TestApi.ReadAsync<MyHomeworkDto>(await client.GetAsync($"/api/my/homework/{today}"));
            Assert.True(unlocked.CanAnswer);
            Assert.Null(unlocked.LockedBy);
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/my/homework/{today}/answers/{setup.WrittenId}", new SaveAnswerRequest { Text = "التيار" })).StatusCode);
        }

        [Fact]
        public async Task A_missed_homework_does_not_lock_the_next_one_and_a_handed_in_one_cannot_be_reopened()
        {
            var setup = await SetupAsync();
            var yesterday = (await HomeworkAsync(setup, Today.AddDays(-1))).Targets[0].TargetId;
            var today = (await HomeworkAsync(setup, Today)).Targets[0].TargetId;
            var (student, client) = await StudentAsync(setup);

            // Missed yesterday (counts as zero) — today's homework is open, not locked.
            Assert.True((await TestApi.ReadAsync<MyHomeworkDto>(await client.GetAsync($"/api/my/homework/{today}"))).CanAnswer);

            await HandInAsync(client, today);
            var refused = await TestApi.PostAsync(setup.TeacherClient, $"/api/homework/targets/{today}/students/{student.Id}/reopen", new ReopenRequest { Hours = 24 });
            await TestApi.AssertProblemAsync(refused, HttpStatusCode.Conflict, "Homework.AlreadyHandedIn");

            var stranger = await _api.CreateStudentAsync(setup.TeacherClient, (await _api.CreateGroupAsync(setup.TeacherClient)).Id);
            var notInGroup = await TestApi.PostAsync(setup.TeacherClient, $"/api/homework/targets/{yesterday}/students/{stranger.Id}/reopen", new ReopenRequest { Hours = 24 });
            await TestApi.AssertProblemAsync(notInGroup, HttpStatusCode.NotFound, "Homework.StudentNotInGroup");
        }

        // ---------- The monthly board (E13) ----------

        [Fact]
        public async Task The_board_shows_each_lessons_homework_and_filters_who_did_not_hand_in()
        {
            var setup = await SetupAsync();
            var day = Today.AddDays(-1);
            var target = (await HomeworkAsync(setup, day, quizQuestions: 0)).Targets[0].TargetId;
            var (missing, _) = await StudentAsync(setup);
            var (worker, workerClient) = await StudentAsync(setup);

            // The worker hands in with a new deadline; the other student misses it.
            await TestApi.PostAsync(setup.TeacherClient, $"/api/homework/targets/{target}/students/{worker.Id}/reopen", new ReopenRequest { Hours = 24 });
            await HandInAsync(workerClient, target);

            var board = await TestApi.ReadAsync<BoardDto>(await setup.TeacherClient.GetAsync($"/api/board?groupId={setup.Group.Id}&year={day.Year}&month={day.Month}"));
            Assert.True(board.CanSeeHomework);
            Assert.Equal(StudentHomeworkState.Missed, board.Rows.Single(r => r.StudentId == missing.Id).Homework.Single().State);
            Assert.Equal(0, board.Rows.Single(r => r.StudentId == missing.Id).Homework.Single().Score);
            Assert.Equal(StudentHomeworkState.Submitted, board.Rows.Single(r => r.StudentId == worker.Id).Homework.Single().State);

            var filtered = await TestApi.ReadAsync<BoardDto>(await setup.TeacherClient.GetAsync($"/api/board?groupId={setup.Group.Id}&year={day.Year}&month={day.Month}&filter=MissedHomework"));
            Assert.Equal(missing.Id, Assert.Single(filtered.Rows).StudentId);

            // An assistant without the "Exams" permission sees no homework and cannot use the filter.
            var (_, session, assistant) = await _api.CreateAssistantAsync(setup.Teacher);
            await setup.TeacherClient.PutAsJsonAsync($"/api/assistants/{assistant.Id}/permissions", new SetPermissionsRequest { Permissions = ["Attendance"] });
            var assistantClient = _api.WithToken(session.AccessToken);
            var hidden = await TestApi.ReadAsync<BoardDto>(await assistantClient.GetAsync($"/api/board?groupId={setup.Group.Id}&year={day.Year}&month={day.Month}"));
            Assert.False(hidden.CanSeeHomework);
            Assert.All(hidden.Rows, r => Assert.Empty(r.Homework));
            await TestApi.AssertProblemAsync(await assistantClient.GetAsync($"/api/board?groupId={setup.Group.Id}&year={day.Year}&month={day.Month}&filter=MissedHomework"), HttpStatusCode.Forbidden, "Auth.PermissionDenied");
        }
    }
}
