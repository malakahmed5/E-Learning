using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Codes;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.DTOs.Teaching;
using System.Net;
using System.Net.Http.Json;

namespace ELearning.IntegrationTests.Exams
{
    // Module 5, phase 3 (docs/12: E8, E10, E11, E17): online exams.
    [Collection(ApiCollection.Name)]
    public class ExamTests
    {
        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public ExamTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateTime Now => _fixture.Clock.GetUtcNow().UtcDateTime;

        private sealed record Setup(CreatedTeacher Teacher, HttpClient TeacherClient, GroupDto Group, int ChapterId, int McqId, int TrueFalseId, int WrittenId, List<int> EasyPool);

        private async Task<Setup> SetupAsync()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await _api.CreateGroupAsync(client);
            var chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(client, "/api/chapters", new CreateChapterRequest { Name = "الكهربية", GradeLevel = 1 }));

            async Task<int> AddAsync(SaveQuestionRequest question)
            {
                question.ChapterId = chapter.Id;
                return (await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(client, "/api/questions", question))).Id;
            }

            var mcq = await AddAsync(new SaveQuestionRequest
            {
                Type = QuestionKind.MultipleChoice, Difficulty = Difficulty.Medium, Text = "وحدة المقاومة؟", Points = 2,
                Choices = [new() { Text = "فولت" }, new() { Text = "أوم", IsCorrect = true }, new() { Text = "أمبير" }, new() { Text = "وات" }],
            });
            var trueFalse = await AddAsync(new SaveQuestionRequest { Type = QuestionKind.TrueFalse, Difficulty = Difficulty.Medium, Text = "المقاومة تقل بزيادة الطول", CorrectAnswer = false, Points = 1 });
            var written = await AddAsync(new SaveQuestionRequest { Type = QuestionKind.Written, Difficulty = Difficulty.Hard, Text = "اشرح قانون أوم", ModelAnswer = "I = V / R", Points = 5 });
            var easy = new List<int>();
            for (var i = 1; i <= 6; i++)
            {
                easy.Add(await AddAsync(new SaveQuestionRequest
                {
                    Type = QuestionKind.MultipleChoice, Difficulty = Difficulty.Easy, Text = $"سهل {i}",
                    Choices = [new() { Text = "صح", IsCorrect = true }, new() { Text = "غلط" }],
                }));
            }
            return new Setup(teacher, client, group, chapter.Id, mcq, trueFalse, written, easy);
        }

        // A window exam running now (started an hour ago, ends in an hour, 30 minutes per student) unless told otherwise.
        private static CreateExamRequest WindowExam(Setup setup, DateTime now, params int[] questionIds) => new()
        {
            Title = "امتحان الشهر",
            GroupIds = [setup.Group.Id],
            Timing = ExamTimingKind.Window,
            StartsAt = now.AddHours(-1),
            EndsAt = now.AddHours(1),
            DurationMinutes = 30,
            Questions = (questionIds.Length > 0 ? questionIds : [setup.McqId, setup.TrueFalseId, setup.WrittenId]).Select(id => new ExamQuestionInput { QuestionId = id }).ToList(),
        };

        private static async Task<ExamDto> CreateAsync(Setup setup, CreateExamRequest request)
        {
            var response = await TestApi.PostAsync(setup.TeacherClient, "/api/exams", request);
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return await TestApi.ReadAsync<ExamDto>(response);
        }

        private async Task<(StudentDto Student, HttpClient Client)> StudentAsync(Setup setup, int? groupId = null)
        {
            var student = await _api.CreateStudentAsync(setup.TeacherClient, groupId ?? setup.Group.Id);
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

        private static async Task<ExamSessionDto> StartAsync(HttpClient student, int examId)
        {
            var response = await student.PostAsync($"/api/my/exams/{examId}/start", null);
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return await TestApi.ReadAsync<ExamSessionDto>(response);
        }

        private static Task<HttpResponseMessage> AnswerAsync(HttpClient student, int attemptId, int questionId, SaveAnswerRequest answer)
        {
            return student.PutAsJsonAsync($"/api/my/exams/attempts/{attemptId}/answers/{questionId}", answer);
        }

        // ---------- Making an exam ----------

        [Fact]
        public async Task An_exam_needs_questions_or_rules_a_real_window_and_enough_questions_for_each_rule()
        {
            var setup = await SetupAsync();

            var both = WindowExam(setup, Now);
            both.Rules = [new ExamRuleInput { ChapterId = setup.ChapterId, Difficulty = Difficulty.Easy, Count = 2 }];
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(setup.TeacherClient, "/api/exams", both), HttpStatusCode.BadRequest, "Exam.QuestionsOrRules");

            var backwards = WindowExam(setup, Now);
            backwards.EndsAt = backwards.StartsAt.AddMinutes(-5);
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(setup.TeacherClient, "/api/exams", backwards), HttpStatusCode.BadRequest, "Exam.Window");

            var tooMany = WindowExam(setup, Now);
            tooMany.Questions = [];
            tooMany.Rules = [new ExamRuleInput { ChapterId = setup.ChapterId, Difficulty = Difficulty.Easy, Count = 7 }];
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(setup.TeacherClient, "/api/exams", tooMany), HttpStatusCode.BadRequest, "Exam.RuleNotEnough");
        }

        // ---------- The whole cycle ----------

        [Fact]
        public async Task A_student_answers_hands_in_and_sees_the_grade_only_after_approval()
        {
            var setup = await SetupAsync();
            var exam = await CreateAsync(setup, WindowExam(setup, Now));
            Assert.Equal(ExamPhase.Running, exam.Phase);
            Assert.Equal(8, exam.MaxScore);
            var (student, client) = await StudentAsync(setup);

            var item = Assert.Single(await TestApi.ReadAsync<List<MyExamItemDto>>(await client.GetAsync("/api/my/exams")));
            Assert.True(item.CanStart);

            var session = await StartAsync(client, exam.Id);
            Assert.True(session.CanAnswer);
            Assert.Equal(3, session.Questions.Count);
            Assert.True(session.DeadlineAt <= Now.AddMinutes(30).AddSeconds(5));
            var mcq = session.Questions.Single(q => q.QuestionId == setup.McqId);
            // Every choice is there once (in this student's order), each with its number in the bank. No right answers.
            Assert.Equal([1, 2, 3, 4], mcq.Choices.Select(c => c.Number).Order());
            Assert.All(session.Questions, q => Assert.Null(q.CorrectChoiceNumber));

            // Starting again while it runs continues the same attempt.
            Assert.Equal(session.AttemptId, (await StartAsync(client, exam.Id)).AttemptId);

            // The right choice is sent by its bank number ("أوم" is number 2), whatever position it was shown in.
            Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(client, session.AttemptId, setup.McqId, new SaveAnswerRequest { ChoiceNumber = 2 })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(client, session.AttemptId, setup.TrueFalseId, new SaveAnswerRequest { TrueFalse = true })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(client, session.AttemptId, setup.WrittenId, new SaveAnswerRequest { Text = "التيار = الجهد / المقاومة" })).StatusCode);
            await TestApi.AssertProblemAsync(await AnswerAsync(client, session.AttemptId, setup.McqId, new SaveAnswerRequest { Text = "x" }), HttpStatusCode.BadRequest, "Homework.AnswerDoesNotFit");

            var submitted = await TestApi.ReadAsync<ExamSessionDto>(await client.PostAsync($"/api/my/exams/attempts/{session.AttemptId}/submit", null));
            Assert.False(submitted.CanAnswer);
            Assert.Null(submitted.Score);
            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/my/exams/{exam.Id}/start", null), HttpStatusCode.Conflict, "Exam.NoAttemptsLeft");

            // Staff: grade the written answer, then approve.
            var results = await TestApi.ReadAsync<ExamResultsDto>(await setup.TeacherClient.GetAsync($"/api/exams/{exam.Id}/results"));
            var row = results.Rows.Single(r => r.StudentId == student.Id);
            Assert.Equal(StudentHomeworkState.Submitted, row.State);
            Assert.Equal(1, row.Ungraded);
            var review = await TestApi.ReadAsync<AttemptReviewDto>(await setup.TeacherClient.GetAsync($"/api/exams/attempts/{row.AttemptId}"));
            Assert.Equal(2, review.Answers.Single(a => a.QuestionId == setup.McqId).AwardedPoints);
            Assert.Equal(0, review.Answers.Single(a => a.QuestionId == setup.TrueFalseId).AwardedPoints);
            await TestApi.AssertProblemAsync(await setup.TeacherClient.PostAsync($"/api/exams/attempts/{row.AttemptId}/approve", null), HttpStatusCode.Conflict, "Homework.StillUngraded");

            var written = review.Answers.Single(a => a.QuestionId == setup.WrittenId);
            await setup.TeacherClient.PutAsJsonAsync($"/api/exams/answers/{written.AnswerId}/grade", new GradeAnswerRequest { Points = 4 });
            var approved = await TestApi.ReadAsync<AttemptReviewDto>(await setup.TeacherClient.PostAsync($"/api/exams/attempts/{row.AttemptId}/approve", null));
            Assert.Equal(6, approved.Score);

            var result = await TestApi.ReadAsync<ExamSessionDto>(await client.GetAsync($"/api/my/exams/attempts/{session.AttemptId}"));
            Assert.Equal(StudentHomeworkState.Approved, result.State);
            Assert.Equal(6, result.Score);
            Assert.Equal(2, result.Questions.Single(q => q.QuestionId == setup.McqId).CorrectChoiceNumber);
            Assert.Equal("I = V / R", result.Questions.Single(q => q.QuestionId == setup.WrittenId).ModelAnswer);
        }

        [Fact]
        public async Task With_rules_each_student_gets_their_own_questions_with_the_same_mix()
        {
            var setup = await SetupAsync();
            var request = WindowExam(setup, Now);
            request.Questions = [];
            request.Rules =
            [
                new ExamRuleInput { ChapterId = setup.ChapterId, Difficulty = Difficulty.Easy, Count = 3, PointsEach = 2 },
                new ExamRuleInput { ChapterId = setup.ChapterId, Difficulty = Difficulty.Hard, Count = 1, PointsEach = 5 },
            ];
            var exam = await CreateAsync(setup, request);
            Assert.True(exam.RandomQuestions);
            Assert.Equal(11, exam.MaxScore);

            foreach (var _ in Enumerable.Range(1, 3))
            {
                var (_, client) = await StudentAsync(setup);
                var session = await StartAsync(client, exam.Id);
                Assert.Equal(4, session.Questions.Count);
                Assert.Equal(3, session.Questions.Count(q => setup.EasyPool.Contains(q.QuestionId)));
                Assert.Single(session.Questions, q => q.QuestionId == setup.WrittenId);
                Assert.Equal(4, session.Questions.Select(q => q.QuestionId).Distinct().Count());
                Assert.Equal(11, session.MaxScore);
            }
        }

        // ---------- Times and who may enter ----------

        [Fact]
        public async Task An_exam_cannot_be_started_before_it_opens_after_it_ends_or_from_another_group()
        {
            var setup = await SetupAsync();
            var later = WindowExam(setup, Now);
            later.StartsAt = Now.AddHours(2);
            later.EndsAt = Now.AddHours(3);
            var upcoming = await CreateAsync(setup, later);
            var earlier = WindowExam(setup, Now);
            earlier.StartsAt = Now.AddHours(-3);
            earlier.EndsAt = Now.AddHours(-2);
            var ended = await CreateAsync(setup, earlier);
            var (_, client) = await StudentAsync(setup);

            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/my/exams/{upcoming.Id}/start", null), HttpStatusCode.Conflict, "Exam.NotStarted");
            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/my/exams/{ended.Id}/start", null), HttpStatusCode.Conflict, "Exam.Ended");
            var states = (await TestApi.ReadAsync<List<MyExamItemDto>>(await client.GetAsync("/api/my/exams"))).ToDictionary(e => e.ExamId, e => e.State);
            Assert.Equal(StudentHomeworkState.Upcoming, states[upcoming.Id]);
            Assert.Equal(StudentHomeworkState.Missed, states[ended.Id]);

            var running = await CreateAsync(setup, WindowExam(setup, Now));
            var other = await _api.CreateGroupAsync(setup.TeacherClient);
            var (_, outsider) = await StudentAsync(setup, other.Id);
            await TestApi.AssertProblemAsync(await outsider.PostAsync($"/api/my/exams/{running.Id}/start", null), HttpStatusCode.NotFound, "Exam.NotFound");
        }

        [Fact]
        public async Task When_the_time_runs_out_the_attempt_is_handed_in_with_what_was_saved()
        {
            var setup = await SetupAsync();
            var (student, client) = await StudentAsync(setup); // logging in takes a moment: do it before the clock starts
            var request = WindowExam(setup, Now);
            var endsAt = Now.AddSeconds(20); // long enough to save one answer on a busy machine
            request.EndsAt = endsAt;
            var exam = await CreateAsync(setup, request);
            var session = await StartAsync(client, exam.Id);
            var saved = await AnswerAsync(client, session.AttemptId, setup.McqId, new SaveAnswerRequest { ChoiceNumber = 2 });
            Assert.True(saved.IsSuccessStatusCode, "The answer must be saved before the time runs out.");

            var left = endsAt - DateTime.UtcNow + TimeSpan.FromSeconds(1);
            if (left > TimeSpan.Zero)
            {
                await Task.Delay(left);
            }

            await TestApi.AssertProblemAsync(await AnswerAsync(client, session.AttemptId, setup.TrueFalseId, new SaveAnswerRequest { TrueFalse = false }), HttpStatusCode.Conflict, "Exam.TimeOver");
            var after = await TestApi.ReadAsync<ExamSessionDto>(await client.GetAsync($"/api/my/exams/attempts/{session.AttemptId}"));
            Assert.False(after.CanAnswer);
            Assert.Equal(StudentHomeworkState.Submitted, after.State);

            var results = await TestApi.ReadAsync<ExamResultsDto>(await setup.TeacherClient.GetAsync($"/api/exams/{exam.Id}/results"));
            var row = results.Rows.Single(r => r.StudentId == student.Id);
            Assert.True(row.TimedOut);
            var review = await TestApi.ReadAsync<AttemptReviewDto>(await setup.TeacherClient.GetAsync($"/api/exams/attempts/{row.AttemptId}"));
            Assert.Equal(2, review.Answers.Single(a => a.QuestionId == setup.McqId).AwardedPoints); // the saved answer counts
            Assert.Equal(0, review.Answers.Single(a => a.QuestionId == setup.TrueFalseId).AwardedPoints);
        }

        // ---------- Anti-cheating (E10) ----------

        [Fact]
        public async Task Leaving_the_exam_page_is_recorded_for_the_teacher()
        {
            var setup = await SetupAsync();
            var exam = await CreateAsync(setup, WindowExam(setup, Now));
            var (_, client) = await StudentAsync(setup);
            var session = await StartAsync(client, exam.Id);

            await TestApi.PostAsync(client, $"/api/my/exams/attempts/{session.AttemptId}/page", new PageEventRequest { Left = true });
            await TestApi.PostAsync(client, $"/api/my/exams/attempts/{session.AttemptId}/page", new PageEventRequest { Left = false });
            await TestApi.PostAsync(client, $"/api/my/exams/attempts/{session.AttemptId}/page", new PageEventRequest { Left = true });
            await client.PostAsync($"/api/my/exams/attempts/{session.AttemptId}/submit", null);
            // After the hand-in nothing more is counted.
            await TestApi.PostAsync(client, $"/api/my/exams/attempts/{session.AttemptId}/page", new PageEventRequest { Left = true });

            var review = await TestApi.ReadAsync<AttemptReviewDto>(await setup.TeacherClient.GetAsync($"/api/exams/attempts/{session.AttemptId}"));
            Assert.Equal(2, review.LeftPageCount);
            Assert.Equal(2, review.LeftAt.Count);
        }

        // ---------- Honour board (E17) ----------

        [Fact]
        public async Task The_honour_board_ranks_approved_students_and_leaves_out_hidden_ones()
        {
            var setup = await SetupAsync();
            // Logging in takes a moment: all the students first, then a short exam.
            var students = new List<(StudentDto Student, HttpClient Client)>();
            for (var i = 0; i < 4; i++)
                students.Add(await StudentAsync(setup));
            var request = WindowExam(setup, Now, setup.McqId, setup.TrueFalseId);
            var exam = await CreateAsync(setup, request); // ends in an hour

            // Three students: full marks, two marks, and full marks but hidden from the board.
            var next = 0;
            async Task<StudentDto> TakeAsync(int? choice, bool? trueFalse)
            {
                var (student, client) = students[next++];
                var session = await StartAsync(client, exam.Id);
                if (choice is not null) await AnswerAsync(client, session.AttemptId, setup.McqId, new SaveAnswerRequest { ChoiceNumber = choice });
                if (trueFalse is not null) await AnswerAsync(client, session.AttemptId, setup.TrueFalseId, new SaveAnswerRequest { TrueFalse = trueFalse });
                await client.PostAsync($"/api/my/exams/attempts/{session.AttemptId}/submit", null);
                await setup.TeacherClient.PostAsync($"/api/exams/attempts/{session.AttemptId}/approve", null);
                return student;
            }

            var top = await TakeAsync(2, false);
            var second = await TakeAsync(2, true);
            var hidden = await TakeAsync(2, false);
            await setup.TeacherClient.PutAsJsonAsync($"/api/students/{hidden.Id}", new UpdateStudentRequest
            {
                FullName = hidden.FullName, GroupId = hidden.GroupId, ParentName = hidden.ParentName, ParentConsent = true, HideFromHonorBoard = true,
            });

            var board = await TestApi.ReadAsync<List<HonourEntryDto>>(await setup.TeacherClient.GetAsync($"/api/exams/{exam.Id}/honour"));
            Assert.Equal([top.FullName, second.FullName], board.Select(b => b.StudentName));
            Assert.Equal([1, 2], board.Select(b => b.Rank));
            Assert.Equal(3, board[0].Score);

            // Students see it only after the exam ends.
            var viewer = students[3].Client;
            Assert.Empty(await TestApi.ReadAsync<List<HonourEntryDto>>(await viewer.GetAsync($"/api/my/exams/{exam.Id}/honour")));
            _fixture.Clock.Offset = TimeSpan.FromMinutes(61); // after the exam ended
            try
            {
                Assert.Equal(2, (await TestApi.ReadAsync<List<HonourEntryDto>>(await viewer.GetAsync($"/api/my/exams/{exam.Id}/honour"))).Count);
            }
            finally
            {
                _fixture.Clock.Offset = TimeSpan.Zero;
            }
        }

        [Fact]
        public async Task An_assistant_without_the_exams_permission_and_students_cannot_use_the_staff_side()
        {
            var setup = await SetupAsync();
            var exam = await CreateAsync(setup, WindowExam(setup, Now));
            var (_, session, assistant) = await _api.CreateAssistantAsync(setup.Teacher);
            await setup.TeacherClient.PutAsJsonAsync($"/api/assistants/{assistant.Id}/permissions", new SetPermissionsRequest { Permissions = ["Students"] });
            await TestApi.AssertProblemAsync(await _api.WithToken(session.AccessToken).GetAsync($"/api/exams/{exam.Id}/results"), HttpStatusCode.Forbidden, "Auth.PermissionDenied");

            var (_, client) = await StudentAsync(setup);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/exams")).StatusCode);

            // An exam that students started cannot be deleted.
            await StartAsync(client, exam.Id);
            await TestApi.AssertProblemAsync(await setup.TeacherClient.DeleteAsync($"/api/exams/{exam.Id}"), HttpStatusCode.Conflict, "Exam.HasAttempts");
        }
    }
}
