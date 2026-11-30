using ELearning.IntegrationTests.Infrastructure;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Exams;
using ELearning.Shared.DTOs.Teaching;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace ELearning.IntegrationTests.Exams
{
    // Module 5, phase 1 (docs/12: E1–E5, E12): chapters and topics per year, and the question bank.
    [Collection(ApiCollection.Name)]
    public class QuestionBankTests
    {
        private static readonly byte[] TinyPng =
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

        private readonly TestApi _api;

        public QuestionBankTests(ApiFixture fixture)
        {
            _api = new TestApi(fixture);
        }

        private static async Task<ChapterDto> AddChapterAsync(HttpClient staff, string name, int gradeLevel = 1)
        {
            var response = await TestApi.PostAsync(staff, "/api/chapters", new CreateChapterRequest { Name = name, GradeLevel = gradeLevel });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await TestApi.ReadAsync<ChapterDto>(response);
        }

        private static async Task<List<ChapterDto>> ChaptersAsync(HttpClient staff, int gradeLevel = 1, bool includeArchived = false)
        {
            return await TestApi.ReadAsync<List<ChapterDto>>(await staff.GetAsync($"/api/chapters?gradeLevel={gradeLevel}&includeArchived={includeArchived}"));
        }

        private static SaveQuestionRequest MultipleChoice(int chapterId, int? topicId = null, string text = "وحدة قياس المقاومة هي؟") => new()
        {
            ChapterId = chapterId,
            TopicId = topicId,
            Type = QuestionKind.MultipleChoice,
            Difficulty = Difficulty.Easy,
            Text = text,
            Points = 2,
            Choices =
            [
                new() { Text = "الأوم", IsCorrect = true },
                new() { Text = "الفولت" },
                new() { Text = "الأمبير" },
            ],
        };

        // ---------- Chapters and topics ----------

        [Fact]
        public async Task Chapters_are_kept_per_year_in_order_and_can_be_moved()
        {
            var teacher = _api.TeacherClient(await _api.CreateTeacherAsync());
            var first = await AddChapterAsync(teacher, "الكهربية");
            var second = await AddChapterAsync(teacher, "المغناطيسية");
            await AddChapterAsync(teacher, "الكهربية", gradeLevel: 2); // the same name in another year is fine

            Assert.Equal(["الكهربية", "المغناطيسية"], (await ChaptersAsync(teacher)).Select(c => c.Name));

            var move = await teacher.PutAsJsonAsync($"/api/chapters/{second.Id}/move", new MoveRequest { Direction = -1 });
            Assert.Equal(HttpStatusCode.NoContent, move.StatusCode);
            Assert.Equal(["المغناطيسية", "الكهربية"], (await ChaptersAsync(teacher)).Select(c => c.Name));

            // Moving the first one further up changes nothing.
            await teacher.PutAsJsonAsync($"/api/chapters/{second.Id}/move", new MoveRequest { Direction = -1 });
            Assert.Equal(["المغناطيسية", "الكهربية"], (await ChaptersAsync(teacher)).Select(c => c.Name));
            Assert.Single(await ChaptersAsync(teacher, gradeLevel: 2));
            Assert.NotEqual(first.Id, second.Id);
        }

        [Fact]
        public async Task A_chapter_name_is_refused_twice_in_the_same_year_until_the_first_is_archived()
        {
            var teacher = _api.TeacherClient(await _api.CreateTeacherAsync());
            var chapter = await AddChapterAsync(teacher, "الكهربية");

            var again = await TestApi.PostAsync(teacher, "/api/chapters", new CreateChapterRequest { Name = " الكهربية ", GradeLevel = 1 });
            await TestApi.AssertProblemAsync(again, HttpStatusCode.Conflict, "Exams.ChapterNameTaken");

            Assert.Equal(HttpStatusCode.NoContent, (await teacher.PutAsJsonAsync($"/api/chapters/{chapter.Id}/archive", new SetArchivedRequest { IsArchived = true })).StatusCode);
            Assert.Empty(await ChaptersAsync(teacher));
            Assert.Single(await ChaptersAsync(teacher, includeArchived: true));

            var newOne = await AddChapterAsync(teacher, "الكهربية");

            // The archived one cannot come back while the new one has its name.
            var restore = await teacher.PutAsJsonAsync($"/api/chapters/{chapter.Id}/archive", new SetArchivedRequest { IsArchived = false });
            await TestApi.AssertProblemAsync(restore, HttpStatusCode.Conflict, "Exams.ChapterNameTaken");
            Assert.NotEqual(chapter.Id, newOne.Id);
        }

        [Fact]
        public async Task Topics_belong_to_a_chapter_and_cannot_be_added_to_an_archived_one()
        {
            var teacher = _api.TeacherClient(await _api.CreateTeacherAsync());
            var chapter = await AddChapterAsync(teacher, "الكهربية");

            var withTopic = await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(teacher, $"/api/chapters/{chapter.Id}/topics", new SaveTopicRequest { Name = "قانون أوم" }));
            await TestApi.PostAsync(teacher, $"/api/chapters/{chapter.Id}/topics", new SaveTopicRequest { Name = "التوصيل على التوالي" });
            Assert.Equal("قانون أوم", Assert.Single(withTopic.Topics).Name);

            var sameName = await TestApi.PostAsync(teacher, $"/api/chapters/{chapter.Id}/topics", new SaveTopicRequest { Name = "قانون أوم" });
            await TestApi.AssertProblemAsync(sameName, HttpStatusCode.Conflict, "Exams.TopicNameTaken");

            await teacher.PutAsJsonAsync($"/api/chapters/{chapter.Id}/archive", new SetArchivedRequest { IsArchived = true });
            var onArchived = await TestApi.PostAsync(teacher, $"/api/chapters/{chapter.Id}/topics", new SaveTopicRequest { Name = "جديد" });
            await TestApi.AssertProblemAsync(onArchived, HttpStatusCode.Conflict, "Exams.ChapterArchived");
        }

        // ---------- Questions ----------

        [Fact]
        public async Task A_multiple_choice_question_is_saved_with_its_choices_and_counted_in_its_chapter_and_topic()
        {
            var teacher = _api.TeacherClient(await _api.CreateTeacherAsync());
            var chapter = await AddChapterAsync(teacher, "الكهربية");
            var topic = (await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(teacher, $"/api/chapters/{chapter.Id}/topics", new SaveTopicRequest { Name = "قانون أوم" }))).Topics[0];

            var created = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(teacher, "/api/questions", MultipleChoice(chapter.Id, topic.Id)));

            Assert.Equal(QuestionKind.MultipleChoice, created.Type);
            Assert.Equal(["الأوم", "الفولت", "الأمبير"], created.Choices.Select(c => c.Text));
            Assert.True(created.Choices[0].IsCorrect);
            Assert.Equal("قانون أوم", created.TopicName);
            Assert.Equal(1, created.GradeLevel); // taken from the chapter

            var listed = Assert.Single(await ChaptersAsync(teacher));
            Assert.Equal(1, listed.QuestionCount);
            Assert.Equal(1, listed.Topics[0].QuestionCount);
        }

        [Theory]
        [InlineData(0)] // no right answer
        [InlineData(2)] // two right answers
        public async Task A_multiple_choice_question_needs_exactly_one_right_answer(int rightAnswers)
        {
            var teacher = _api.TeacherClient(await _api.CreateTeacherAsync());
            var chapter = await AddChapterAsync(teacher, "الكهربية");
            var request = MultipleChoice(chapter.Id);
            for (var i = 0; i < request.Choices.Count; i++)
                request.Choices[i].IsCorrect = i < rightAnswers;

            var response = await TestApi.PostAsync(teacher, "/api/questions", request);

            await TestApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Exams.ChoicesNeeded");
        }

        [Fact]
        public async Task Repeated_or_empty_choices_and_a_true_false_question_without_its_answer_are_refused()
        {
            var teacher = _api.TeacherClient(await _api.CreateTeacherAsync());
            var chapter = await AddChapterAsync(teacher, "الكهربية");

            var repeated = MultipleChoice(chapter.Id);
            repeated.Choices[2].Text = "الفولت";
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(teacher, "/api/questions", repeated), HttpStatusCode.BadRequest, "Exams.ChoicesRepeated");

            var empty = MultipleChoice(chapter.Id);
            empty.Choices[1].Text = "  ";
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(teacher, "/api/questions", empty), HttpStatusCode.BadRequest, "Exams.ChoiceEmpty");

            var trueFalse = new SaveQuestionRequest { ChapterId = chapter.Id, Type = QuestionKind.TrueFalse, Difficulty = Difficulty.Medium, Text = "المقاومة تزيد بزيادة الطول" };
            await TestApi.AssertProblemAsync(await TestApi.PostAsync(teacher, "/api/questions", trueFalse), HttpStatusCode.BadRequest, "Exams.TrueFalseAnswerNeeded");

            trueFalse.CorrectAnswer = true;
            var saved = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(teacher, "/api/questions", trueFalse));
            Assert.True(saved.CorrectAnswer);
            Assert.Empty(saved.Choices);
        }

        [Fact]
        public async Task A_written_question_keeps_its_model_answer_and_equations_and_changing_the_type_drops_old_choices()
        {
            var teacher = _api.TeacherClient(await _api.CreateTeacherAsync());
            var chapter = await AddChapterAsync(teacher, "الكهربية");
            var created = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(teacher, "/api/questions", MultipleChoice(chapter.Id)));

            var written = new SaveQuestionRequest
            {
                ChapterId = chapter.Id,
                Type = QuestionKind.Written,
                Difficulty = Difficulty.Hard,
                Text = @"احسب التيار إذا كان \(V = 12\) فولت و \(R = \frac{3}{2}\) أوم",
                ModelAnswer = @"\(I = \frac{V}{R} = 8\) أمبير",
                Points = 5,
                Choices = [new() { Text = "ignored", IsCorrect = true }],
            };
            var updated = await TestApi.ReadAsync<QuestionDto>(await teacher.PutAsJsonAsync($"/api/questions/{created.Id}", written));

            Assert.Equal(QuestionKind.Written, updated.Type);
            Assert.Contains(@"\frac{3}{2}", updated.Text);
            Assert.Equal(@"\(I = \frac{V}{R} = 8\) أمبير", updated.ModelAnswer);
            Assert.Empty(updated.Choices);
            Assert.Null(updated.CorrectAnswer);
        }

        [Fact]
        public async Task The_bank_is_filtered_by_chapter_type_difficulty_and_words_and_archived_questions_are_hidden()
        {
            var teacher = _api.TeacherClient(await _api.CreateTeacherAsync());
            var electricity = await AddChapterAsync(teacher, "الكهربية");
            var magnets = await AddChapterAsync(teacher, "المغناطيسية");
            await TestApi.PostAsync(teacher, "/api/questions", MultipleChoice(electricity.Id, text: "وحدة قياس المقاومة هي؟"));
            await TestApi.PostAsync(teacher, "/api/questions", MultipleChoice(magnets.Id, text: "القطب الشمالي يجذب؟"));
            var hard = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(teacher, "/api/questions", new SaveQuestionRequest
            {
                ChapterId = electricity.Id, Type = QuestionKind.Photo, Difficulty = Difficulty.Hard, Text = "ارسم دائرة كهربية بها مقاومتين",
            }));

            async Task<PaginatedResult<QuestionDto>> ListAsync(string query) =>
                await TestApi.ReadAsync<PaginatedResult<QuestionDto>>(await teacher.GetAsync("/api/questions?" + query));

            Assert.Equal(2, (await ListAsync($"chapterId={electricity.Id}")).Count);
            Assert.Equal(1, (await ListAsync("type=Photo")).Count);
            Assert.Equal(1, (await ListAsync("difficulty=Hard")).Count);
            Assert.Equal("القطب الشمالي يجذب؟", Assert.Single((await ListAsync("search=القطب")).Data).Text);
            Assert.Equal(3, (await ListAsync("gradeLevel=1")).Count);

            await teacher.PutAsJsonAsync($"/api/questions/{hard.Id}/archive", new SetArchivedRequest { IsArchived = true });
            Assert.Equal(2, (await ListAsync("gradeLevel=1")).Count);
            Assert.Equal(3, (await ListAsync("gradeLevel=1&includeArchived=true")).Count);
        }

        [Fact]
        public async Task A_topic_of_another_chapter_is_refused()
        {
            var teacher = _api.TeacherClient(await _api.CreateTeacherAsync());
            var electricity = await AddChapterAsync(teacher, "الكهربية");
            var magnets = await AddChapterAsync(teacher, "المغناطيسية");
            var topic = (await TestApi.ReadAsync<ChapterDto>(await TestApi.PostAsync(teacher, $"/api/chapters/{magnets.Id}/topics", new SaveTopicRequest { Name = "الأقطاب" }))).Topics[0];

            var response = await TestApi.PostAsync(teacher, "/api/questions", MultipleChoice(electricity.Id, topic.Id));

            await TestApi.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Exams.TopicOtherChapter");
        }

        // ---------- Pictures ----------

        [Fact]
        public async Task A_picture_is_accepted_only_if_it_really_is_a_picture_and_is_served_to_staff()
        {
            var teacher = _api.TeacherClient(await _api.CreateTeacherAsync());

            static MultipartFormDataContent Upload(byte[] bytes, string name)
            {
                var file = new ByteArrayContent(bytes);
                file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                return new MultipartFormDataContent { { file, "file", name } };
            }

            var fake = await teacher.PostAsync("/api/questions/images", Upload("<script>alert(1)</script>"u8.ToArray(), "evil.png"));
            await TestApi.AssertProblemAsync(fake, HttpStatusCode.BadRequest, "Exams.ImageType");

            var uploaded = await TestApi.ReadAsync<UploadedImageDto>(await teacher.PostAsync("/api/questions/images", Upload(TinyPng, "circuit.png")));
            var image = await teacher.GetAsync($"/api/questions/images/{uploaded.Id}");
            Assert.Equal(HttpStatusCode.OK, image.StatusCode);
            Assert.Equal("image/png", image.Content.Headers.ContentType!.MediaType);
            Assert.Equal(TinyPng, await image.Content.ReadAsByteArrayAsync());

            Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Anonymous().GetAsync($"/api/questions/images/{uploaded.Id}")).StatusCode);
        }

        // ---------- Who may use it ----------

        [Fact]
        public async Task An_assistant_without_the_exams_permission_is_refused_and_a_student_never_gets_in()
        {
            var created = await _api.CreateTeacherAsync();
            var teacher = _api.TeacherClient(created);
            var (_, session, assistant) = await _api.CreateAssistantAsync(created);
            var assistantClient = _api.WithToken(session.AccessToken);
            var chapter = await AddChapterAsync(teacher, "الكهربية");

            // With every permission (the default), the assistant works in the bank.
            Assert.Equal(HttpStatusCode.OK, (await TestApi.PostAsync(assistantClient, "/api/questions", MultipleChoice(chapter.Id))).StatusCode);

            // Without "Exams": refused at once, with the same token.
            await teacher.PutAsJsonAsync($"/api/assistants/{assistant.Id}/permissions", new SetPermissionsRequest { Permissions = ["Students", "Attendance"] });
            await TestApi.AssertProblemAsync(await assistantClient.GetAsync("/api/questions"), HttpStatusCode.Forbidden, "Auth.PermissionDenied");
            await TestApi.AssertProblemAsync(await assistantClient.GetAsync("/api/chapters?gradeLevel=1"), HttpStatusCode.Forbidden, "Auth.PermissionDenied");

            var (_, studentClient) = await _api.NewLoggedInStudentAsync(created);
            Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync("/api/questions")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync("/api/chapters?gradeLevel=1")).StatusCode);
        }

        [Fact]
        public async Task One_teacher_never_sees_another_teachers_bank()
        {
            var first = _api.TeacherClient(await _api.CreateTeacherAsync());
            var second = _api.TeacherClient(await _api.CreateTeacherAsync());
            var chapter = await AddChapterAsync(first, "الكهربية");
            var question = await TestApi.ReadAsync<QuestionDto>(await TestApi.PostAsync(first, "/api/questions", MultipleChoice(chapter.Id)));

            Assert.Empty(await ChaptersAsync(second));
            Assert.Equal(0, (await TestApi.ReadAsync<PaginatedResult<QuestionDto>>(await second.GetAsync("/api/questions"))).Count);
            // Each teacher has an own database, so the same number points to nothing (or to their own question).
            var other = await second.GetAsync($"/api/questions/{question.Id}");
            Assert.NotEqual(HttpStatusCode.OK, other.StatusCode);
        }
    }
}
