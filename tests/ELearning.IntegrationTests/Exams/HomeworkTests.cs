using ELearning.IntegrationTests.Infrastructure;
using ELearning.Services.Tracking;
using ELearning.Shared.DTOs.Auth;
using ELearning.Shared.DTOs.Codes;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.DTOs.Teaching;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace ELearning.IntegrationTests.Exams
{
    // Module 5, phase 2 (docs/12: E6, E9, E11, E12, E14): homework from the bank, tied to a lesson.
    // The groups here have a lesson every day from 00:00 to 00:01 (Cairo), so today's homework is open
    // from 00:01 until midnight, yesterday's is closed and tomorrow's has not opened.
    [Collection(ApiCollection.Name)]
    public class HomeworkTests
    {
        private static readonly byte[] TinyPng =
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

        private readonly ApiFixture _fixture;
        private readonly TestApi _api;

        public HomeworkTests(ApiFixture fixture)
        {
            _fixture = fixture;
            _api = new TestApi(fixture);
        }

        private DateOnly Today => LessonCalendar.EgyptToday(_fixture.Clock);

        private sealed record Setup(CreatedTeacher Teacher, HttpClient TeacherClient, GroupDto Group, int McqId, int TrueFalseId, int WrittenId);

        private async Task<GroupDto> EveryDayGroupAsync(HttpClient staff, int gradeLevel = 1)
        {
            var response = await TestApi.PostAsync(staff, "/api/groups", new SaveGroupRequest
            {
                Name = "Every day " + Guid.NewGuid().ToString("N")[..6],
                GradeLevel = gradeLevel,
                Schedules = Enum.GetValues<DayOfWeek>()
                    .Select(day => new ScheduleDto { DayOfWeek = day, StartTime = new TimeOnly(0, 0), EndTime = new TimeOnly(0, 1) })
                    .ToList(),
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await TestApi.ReadAsync<GroupDto>(response);
        }

        private async Task<Setup> SetupAsync()
        {
            var teacher = await _api.CreateTeacherAsync();
            var client = _api.TeacherClient(teacher);
            var group = await EveryDayGroupAsync(client);

            var chapter = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(client, "/api/chapters", new CreateChapterRequest { Name = "الكهربية", GradeLevel = 1 }));
            async Task<int> AddAsync(SaveQuestionRequest question)
            {
                question.ChapterId = chapter.Id;
                var response = await TestApi.PostAsync(client, "/api/questions", question);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                return (await TestApi.ReadAsync<QuestionDto>(response)).Id;
            }

            var mcq = await AddAsync(new SaveQuestionRequest
            {
                Type = QuestionKind.MultipleChoice, Difficulty = Difficulty.Easy, Text = "وحدة المقاومة؟", Points = 2,
                Choices = [new() { Text = "فولت" }, new() { Text = "أوم", IsCorrect = true }, new() { Text = "أمبير" }],
            });
            var trueFalse = await AddAsync(new SaveQuestionRequest { Type = QuestionKind.TrueFalse, Difficulty = Difficulty.Easy, Text = "المقاومة تقل بزيادة الطول", CorrectAnswer = false, Points = 1 });
            var written = await AddAsync(new SaveQuestionRequest { Type = QuestionKind.Written, Difficulty = Difficulty.Hard, Text = "اشرح قانون أوم", ModelAnswer = "I = V / R", Points = 5 });
            return new Setup(teacher, client, group, mcq, trueFalse, written);
        }

        private static async Task<HomeworkDetailDto> CreateHomeworkAsync(Setup setup, DateOnly lessonDate, params int[] groupIds)
        {
            var response = await TestApi.PostAsync(setup.TeacherClient, "/api/homework", new CreateHomeworkRequest
            {
                Title = "واجب " + lessonDate,
                LessonDate = lessonDate,
                GroupIds = groupIds.Length > 0 ? groupIds.ToList() : [setup.Group.Id],
                CloseHoursBefore = 0,
                QuestionIds = [setup.McqId, setup.TrueFalseId, setup.WrittenId],
            });
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return await TestApi.ReadAsync<HomeworkDetailDto>(response);
        }

        // A student of the group, logged in, with a free week (homework needs a running subscription).
        private async Task<(StudentDto Student, HttpClient Client)> StudentAsync(Setup setup, int? groupId = null, bool subscribed = true)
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
            if (subscribed)
                Assert.Equal(HttpStatusCode.OK, (await TestApi.RedeemAsync(client, await _api.NewCodeAsync(CodeKind.FreeWeek))).StatusCode);
            return (student, client);
        }

        private static Task<HttpResponseMessage> AnswerAsync(HttpClient student, int targetId, int questionId, SaveAnswerRequest answer)
        {
            return student.PutAsJsonAsync($"/api/my/homework/{targetId}/answers/{questionId}", answer);
        }

        // ---------- Making homework ----------

        [Fact]
        public async Task Homework_for_a_lesson_opens_after_the_lesson_and_closes_before_the_next_one()
        {
            var setup = await SetupAsync();
            var second = await EveryDayGroupAsync(setup.TeacherClient);

            var homework = await CreateHomeworkAsync(setup, Today, setup.Group.Id, second.Id);

            Assert.Equal(2, homework.Targets.Count);
            Assert.Equal(3, homework.QuestionCount);
            Assert.Equal(8, homework.MaxScore);
            var target = homework.Targets[0];
            Assert.Equal(LessonCalendar.EgyptToUtc(Today.ToDateTime(new TimeOnly(0, 1))), target.OpensAt);
            Assert.Equal(LessonCalendar.EgyptToUtc(Today.AddDays(1).ToDateTime(new TimeOnly(0, 0))), target.ClosesAt);

            var list = await TestApi.ReadAsync<List<HomeworkDto>>(await setup.TeacherClient.GetAsync($"/api/homework?groupId={second.Id}"));
            Assert.Equal(homework.Id, Assert.Single(list).Id);
        }

        [Fact]
        public async Task Homework_is_refused_for_a_day_without_a_lesson_a_lesson_that_has_one_and_groups_of_two_years()
        {
            var setup = await SetupAsync();
            var twiceAWeek = await _api.CreateGroupAsync(setup.TeacherClient); // Saturday and Tuesday
            var monday = new DateOnly(2026, 11, 30);

            var noLesson = await TestApi.PostAsync(setup.TeacherClient, "/api/homework", new CreateHomeworkRequest
            {
                Title = "واجب تجربة", LessonDate = monday, GroupIds = [twiceAWeek.Id], QuestionIds = [setup.McqId],
            });
            await TestApi.AssertProblemAsync(noLesson, HttpStatusCode.BadRequest, "Homework.NotALessonDay");

            await CreateHomeworkAsync(setup, Today);
            var again = await TestApi.PostAsync(setup.TeacherClient, "/api/homework", new CreateHomeworkRequest
            {
                Title = "واجب تجربة", LessonDate = Today, GroupIds = [setup.Group.Id], QuestionIds = [setup.McqId],
            });
            await TestApi.AssertProblemAsync(again, HttpStatusCode.Conflict, "Homework.LessonHasHomework");

            var otherYear = await EveryDayGroupAsync(setup.TeacherClient, gradeLevel: 2);
            var mixed = await TestApi.PostAsync(setup.TeacherClient, "/api/homework", new CreateHomeworkRequest
            {
                Title = "واجب تجربة", LessonDate = Today.AddDays(1), GroupIds = [setup.Group.Id, otherYear.Id], QuestionIds = [setup.McqId],
            });
            await TestApi.AssertProblemAsync(mixed, HttpStatusCode.BadRequest, "Homework.GroupsOfOneYear");

            // A question of another year does not fit the homework.
            var wrongYear = await TestApi.PostAsync(setup.TeacherClient, "/api/homework", new CreateHomeworkRequest
            {
                Title = "واجب تجربة", LessonDate = Today.AddDays(1), GroupIds = [otherYear.Id], QuestionIds = [setup.McqId],
            });
            await TestApi.AssertProblemAsync(wrongYear, HttpStatusCode.BadRequest, "Homework.QuestionsNotUsable");
        }

        // ---------- The whole cycle ----------

        [Fact]
        public async Task A_student_answers_hands_in_and_sees_the_grade_and_right_answers_only_after_approval()
        {
            var setup = await SetupAsync();
            var homework = await CreateHomeworkAsync(setup, Today);
            var targetId = homework.Targets[0].TargetId;
            var (student, client) = await StudentAsync(setup);

            // The list and the questions: never the right answers before approval.
            var item = Assert.Single(await TestApi.ReadAsync<List<MyHomeworkItemDto>>(await client.GetAsync("/api/my/homework")));
            Assert.Equal(StudentHomeworkState.Open, item.State);
            var open = await TestApi.ReadAsync<MyHomeworkDto>(await client.GetAsync($"/api/my/homework/{targetId}"));
            Assert.True(open.CanAnswer);
            Assert.All(open.Questions, q => { Assert.Null(q.CorrectChoiceNumber); Assert.Null(q.CorrectAnswer); Assert.Null(q.ModelAnswer); });
            Assert.Equal(["فولت", "أوم", "أمبير"], open.Questions[0].Choices);

            // Right multiple choice, wrong true/false, a written answer. An answer of the wrong kind is refused.
            await TestApi.AssertProblemAsync(await AnswerAsync(client, targetId, setup.McqId, new SaveAnswerRequest { TrueFalse = true }), HttpStatusCode.BadRequest, "Homework.AnswerDoesNotFit");
            Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(client, targetId, setup.McqId, new SaveAnswerRequest { ChoiceNumber = 2 })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(client, targetId, setup.TrueFalseId, new SaveAnswerRequest { TrueFalse = true })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(client, targetId, setup.WrittenId, new SaveAnswerRequest { Text = "التيار = الجهد / المقاومة" })).StatusCode);

            var submitted = await TestApi.ReadAsync<MyHomeworkDto>(await client.PostAsync($"/api/my/homework/{targetId}/submit", null));
            Assert.Equal(StudentHomeworkState.Submitted, submitted.State);
            Assert.False(submitted.CanAnswer);
            Assert.Null(submitted.Score);
            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/my/homework/{targetId}/submit", null), HttpStatusCode.Conflict, "Homework.AlreadySubmitted");
            await TestApi.AssertProblemAsync(await AnswerAsync(client, targetId, setup.McqId, new SaveAnswerRequest { ChoiceNumber = 1 }), HttpStatusCode.Conflict, "Homework.AlreadySubmitted");

            // Staff: the row waits for grading; approval waits for the written answer.
            var rows = await TestApi.ReadAsync<TargetSubmissionsDto>(await setup.TeacherClient.GetAsync($"/api/homework/targets/{targetId}/submissions"));
            var row = Assert.Single(rows.Rows, r => r.StudentId == student.Id);
            Assert.Equal(StudentHomeworkState.Submitted, row.State);
            Assert.Equal(1, row.Ungraded);

            await TestApi.AssertProblemAsync(await setup.TeacherClient.PostAsync($"/api/homework/submissions/{row.SubmissionId}/approve", null), HttpStatusCode.Conflict, "Homework.StillUngraded");

            var review = await TestApi.ReadAsync<SubmissionReviewDto>(await setup.TeacherClient.GetAsync($"/api/homework/submissions/{row.SubmissionId}"));
            Assert.Equal(2, review.Answers.Single(a => a.QuestionId == setup.McqId).AwardedPoints);
            Assert.Equal(0, review.Answers.Single(a => a.QuestionId == setup.TrueFalseId).AwardedPoints);
            var writtenAnswer = review.Answers.Single(a => a.QuestionId == setup.WrittenId);
            Assert.Null(writtenAnswer.AwardedPoints);
            Assert.Equal("I = V / R", writtenAnswer.ModelAnswer); // the grader sees the model answer

            await TestApi.AssertProblemAsync(await setup.TeacherClient.PutAsJsonAsync($"/api/homework/answers/{writtenAnswer.AnswerId}/grade", new GradeAnswerRequest { Points = 6 }), HttpStatusCode.BadRequest, "Homework.PointsTooHigh");
            var mcqAnswerId = review.Answers.Single(a => a.QuestionId == setup.McqId).AnswerId;
            await TestApi.AssertProblemAsync(await setup.TeacherClient.PutAsJsonAsync($"/api/homework/answers/{mcqAnswerId}/grade", new GradeAnswerRequest { Points = 0 }), HttpStatusCode.Conflict, "Homework.AutoGraded");

            var graded = await TestApi.ReadAsync<SubmissionReviewDto>(await setup.TeacherClient.PutAsJsonAsync($"/api/homework/answers/{writtenAnswer.AnswerId}/grade", new GradeAnswerRequest { Points = 4.5m }));
            Assert.Equal(6.5m, graded.Score);
            var approved = await TestApi.ReadAsync<SubmissionReviewDto>(await setup.TeacherClient.PostAsync($"/api/homework/submissions/{row.SubmissionId}/approve", null));
            Assert.Equal(StudentHomeworkState.Approved, approved.State);

            // Now the student sees the grade and the right answers.
            var result = await TestApi.ReadAsync<MyHomeworkDto>(await client.GetAsync($"/api/my/homework/{targetId}"));
            Assert.Equal(StudentHomeworkState.Approved, result.State);
            Assert.Equal(6.5m, result.Score);
            Assert.Equal(8, result.MaxScore);
            Assert.Equal(2, result.Questions.Single(q => q.QuestionId == setup.McqId).CorrectChoiceNumber);
            Assert.False(result.Questions.Single(q => q.QuestionId == setup.TrueFalseId).CorrectAnswer);
            Assert.Equal("I = V / R", result.Questions.Single(q => q.QuestionId == setup.WrittenId).ModelAnswer);
        }

        [Fact]
        public async Task Answers_saved_at_the_same_moment_are_all_kept()
        {
            // Found by the browser test: typing an answer and clicking a choice right away sent two saves at once;
            // both tried to start the hand-in and one answer was lost.
            var setup = await SetupAsync();
            var targetId = (await CreateHomeworkAsync(setup, Today)).Targets[0].TargetId;
            var (_, client) = await StudentAsync(setup);

            var saves = await Task.WhenAll(
                AnswerAsync(client, targetId, setup.WrittenId, new SaveAnswerRequest { Text = "التيار = الجهد / المقاومة" }),
                AnswerAsync(client, targetId, setup.McqId, new SaveAnswerRequest { ChoiceNumber = 2 }),
                AnswerAsync(client, targetId, setup.TrueFalseId, new SaveAnswerRequest { TrueFalse = false }));
            Assert.All(saves, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));

            var saved = await TestApi.ReadAsync<MyHomeworkDto>(await client.GetAsync($"/api/my/homework/{targetId}"));
            Assert.Equal("التيار = الجهد / المقاومة", saved.Questions.Single(q => q.QuestionId == setup.WrittenId).AnswerText);
            Assert.Equal(2, saved.Questions.Single(q => q.QuestionId == setup.McqId).ChoiceNumber);
            Assert.False(saved.Questions.Single(q => q.QuestionId == setup.TrueFalseId).TrueFalse);
        }

        [Fact]
        public async Task Unanswered_questions_count_as_zero_when_handing_in()
        {
            var setup = await SetupAsync();
            var targetId = (await CreateHomeworkAsync(setup, Today)).Targets[0].TargetId;
            var (student, client) = await StudentAsync(setup);

            await client.PostAsync($"/api/my/homework/{targetId}/submit", null);

            var rows = await TestApi.ReadAsync<TargetSubmissionsDto>(await setup.TeacherClient.GetAsync($"/api/homework/targets/{targetId}/submissions"));
            var row = rows.Rows.Single(r => r.StudentId == student.Id);
            Assert.Equal(0, row.Ungraded);
            Assert.Equal(0, row.Score);
        }

        // ---------- Times ----------

        [Fact]
        public async Task Tomorrows_homework_is_not_open_and_yesterdays_is_closed()
        {
            var setup = await SetupAsync();
            var tomorrow = (await CreateHomeworkAsync(setup, Today.AddDays(1))).Targets[0].TargetId;
            var yesterday = (await CreateHomeworkAsync(setup, Today.AddDays(-1))).Targets[0].TargetId;
            var (_, client) = await StudentAsync(setup);

            await TestApi.AssertProblemAsync(await client.GetAsync($"/api/my/homework/{tomorrow}"), HttpStatusCode.Conflict, "Homework.NotOpenYet");

            var closed = await TestApi.ReadAsync<MyHomeworkDto>(await client.GetAsync($"/api/my/homework/{yesterday}"));
            Assert.Equal(StudentHomeworkState.Missed, closed.State);
            Assert.False(closed.CanAnswer);
            await TestApi.AssertProblemAsync(await AnswerAsync(client, yesterday, setup.McqId, new SaveAnswerRequest { ChoiceNumber = 2 }), HttpStatusCode.Conflict, "Homework.Closed");
            await TestApi.AssertProblemAsync(await client.PostAsync($"/api/my/homework/{yesterday}/submit", null), HttpStatusCode.Conflict, "Homework.Closed");

            var states = (await TestApi.ReadAsync<List<MyHomeworkItemDto>>(await client.GetAsync("/api/my/homework"))).Select(h => h.State).ToList();
            Assert.Contains(StudentHomeworkState.Upcoming, states);
            Assert.Contains(StudentHomeworkState.Missed, states);
        }

        // ---------- Who may see what ----------

        [Fact]
        public async Task A_student_of_another_group_or_without_a_subscription_cannot_open_the_homework()
        {
            var setup = await SetupAsync();
            var targetId = (await CreateHomeworkAsync(setup, Today)).Targets[0].TargetId;
            var otherGroup = await EveryDayGroupAsync(setup.TeacherClient);

            var (_, outsider) = await StudentAsync(setup, otherGroup.Id);
            await TestApi.AssertProblemAsync(await outsider.GetAsync($"/api/my/homework/{targetId}"), HttpStatusCode.NotFound, "Homework.NotFound");
            Assert.Empty(await TestApi.ReadAsync<List<MyHomeworkItemDto>>(await outsider.GetAsync("/api/my/homework")));

            var (_, unpaid) = await StudentAsync(setup, subscribed: false);
            await TestApi.AssertProblemAsync(await unpaid.GetAsync($"/api/my/homework/{targetId}"), HttpStatusCode.Forbidden, "Subscription.Required");

            // Students never reach the staff side.
            Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync("/api/homework")).StatusCode);
        }

        [Fact]
        public async Task An_assistant_without_the_exams_permission_cannot_make_or_grade_homework()
        {
            var setup = await SetupAsync();
            var (_, session, assistant) = await _api.CreateAssistantAsync(setup.Teacher);
            var assistantClient = _api.WithToken(session.AccessToken);
            await setup.TeacherClient.PutAsJsonAsync($"/api/assistants/{assistant.Id}/permissions", new SetPermissionsRequest { Permissions = ["Students", "Attendance"] });

            await TestApi.AssertProblemAsync(await assistantClient.GetAsync("/api/homework"), HttpStatusCode.Forbidden, "Auth.PermissionDenied");
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(assistantClient, "/api/homework", new CreateHomeworkRequest
            {
                Title = "واجب تجربة", LessonDate = Today, GroupIds = [setup.Group.Id], QuestionIds = [setup.McqId],
            }), HttpStatusCode.Forbidden, "Auth.PermissionDenied");
        }

        [Fact]
        public async Task A_photo_answer_uses_only_the_students_own_photo_and_staff_can_see_it()
        {
            var setup = await SetupAsync();
            var chapterId = (await TestApi.ReadAsync<List<ChapterDto>>(await setup.TeacherClient.GetAsync("/api/chapters?gradeLevel=1")))[0].Id;
            var photoQuestion = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(setup.TeacherClient, "/api/questions", new SaveQuestionRequest
            {
                ChapterId = chapterId, Type = QuestionKind.Photo, Difficulty = Difficulty.Medium, Text = "ارسم الدائرة", Points = 3,
            }));
            var homework = await TestApi.ReadAsync<HomeworkDetailDto>(await TestApi.PostAsync(setup.TeacherClient, "/api/homework", new CreateHomeworkRequest
            {
                Title = "صور", LessonDate = Today, GroupIds = [setup.Group.Id], QuestionIds = [photoQuestion.Id],
            }));
            var targetId = homework.Targets[0].TargetId;
            var (_, first) = await StudentAsync(setup);
            var (_, second) = await StudentAsync(setup);

            static MultipartFormDataContent Upload(byte[] bytes)
            {
                var file = new ByteArrayContent(bytes);
                file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                return new MultipartFormDataContent { { file, "file", "solution.png" } };
            }

            await TestApi.AssertProblemAsync(await first.PostAsync("/api/my/homework/photos", Upload("not a picture"u8.ToArray())), HttpStatusCode.BadRequest, "Exams.ImageType");
            var photo = await TestApi.ReadAsync<UploadedImageDto>(await first.PostAsync("/api/my/homework/photos", Upload(TinyPng)));

            // Another student cannot hand in someone else's photo, or download it.
            await TestApi.AssertProblemAsync(await AnswerAsync(second, targetId, photoQuestion.Id, new SaveAnswerRequest { PhotoId = photo.Id }), HttpStatusCode.NotFound, "Exams.ImageNotFound");
            Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync($"/api/my/homework/photos/{photo.Id}")).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(first, targetId, photoQuestion.Id, new SaveAnswerRequest { PhotoId = photo.Id })).StatusCode);
            await first.PostAsync($"/api/my/homework/{targetId}/submit", null);

            var staffPhoto = await setup.TeacherClient.GetAsync($"/api/homework/photos/{photo.Id}");
            Assert.Equal(TinyPng, await staffPhoto.Content.ReadAsByteArrayAsync());
        }

        [Fact]
        public async Task Homework_that_students_started_cannot_be_deleted()
        {
            var setup = await SetupAsync();
            var homework = await CreateHomeworkAsync(setup, Today);
            var empty = await CreateHomeworkAsync(setup, Today.AddDays(1));
            var (_, client) = await StudentAsync(setup);
            await AnswerAsync(client, homework.Targets[0].TargetId, setup.McqId, new SaveAnswerRequest { ChoiceNumber = 1 });

            await TestApi.AssertProblemAsync(await setup.TeacherClient.DeleteAsync($"/api/homework/{homework.Id}"), HttpStatusCode.Conflict, "Homework.HasSubmissions");
            Assert.Equal(HttpStatusCode.NoContent, (await setup.TeacherClient.DeleteAsync($"/api/homework/{empty.Id}")).StatusCode);
        }
    }
}
