using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using ELearning.Services.Ai;
using Microsoft.Extensions.Options;

namespace ELearning.UnitTests.Ai
{
    // Module 6 (docs/13: A1): what is sent to OpenAI and how its answer is read, without calling OpenAI.
    public class OpenAiProviderTests
    {
        private sealed class Recorder(HttpStatusCode status, string body) : HttpMessageHandler
        {
            public HttpRequestMessage? Request { get; private set; }
            public JsonNode? Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Request = request;
                Body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            }
        }

        // The shape of a Responses API answer: output[] → message → content[] → output_text.
        private static string Answer(string json) => new JsonObject
        {
            ["output"] = new JsonArray
            {
                new JsonObject { ["type"] = "reasoning" },
                new JsonObject
                {
                    ["type"] = "message",
                    ["content"] = new JsonArray { new JsonObject { ["type"] = "output_text", ["text"] = json } },
                },
            },
        }.ToJsonString();

        private static (OpenAiProvider Provider, Recorder Recorder) Make(HttpStatusCode status, string body, string? key = "sk-test")
        {
            var recorder = new Recorder(status, body);
            var provider = new OpenAiProvider(new HttpClient(recorder), Options.Create(new AiOptions { Provider = "OpenAI", ApiKey = key, Model = "test-model" }));
            return (provider, recorder);
        }

        [Fact]
        public async Task Questions_are_asked_with_a_json_schema_and_the_teachers_pdf_and_read_back()
        {
            var (provider, recorder) = Make(HttpStatusCode.OK, Answer("""
                {"questions":[{"type":"MultipleChoice","text":"وحدة المقاومة؟","choices":["فولت","أوم","أمبير","وات"],"correctChoice":2,"correctAnswer":null,"modelAnswer":null},
                              {"type":"TrueFalse","text":"التيار يقاس بالأمبير","choices":[],"correctChoice":null,"correctAnswer":true,"modelAnswer":null}]}
                """));

            var questions = await provider.GenerateQuestionsAsync(new AiGenerateRequest
            {
                GradeName = "الصف الأول الثانوي", ChapterName = "الكهربية", Count = 2, MaterialPdf = [1, 2, 3], MaterialFileName = "ملزمة.pdf",
            }, CancellationToken.None);

            Assert.Equal(2, questions.Count);
            Assert.Equal(["فولت", "أوم", "أمبير", "وات"], questions[0].Choices);
            Assert.Equal(2, questions[0].CorrectChoice);
            Assert.True(questions[1].CorrectAnswer);

            Assert.Equal("Bearer", recorder.Request!.Headers.Authorization!.Scheme);
            Assert.Equal("sk-test", recorder.Request.Headers.Authorization.Parameter);
            Assert.EndsWith("/v1/responses", recorder.Request.RequestUri!.AbsoluteUri);
            Assert.Equal("test-model", recorder.Body!["model"]!.GetValue<string>());
            Assert.Equal("json_schema", recorder.Body["text"]!["format"]!["type"]!.GetValue<string>());
            Assert.True(recorder.Body["text"]!["format"]!["strict"]!.GetValue<bool>());
            var parts = recorder.Body["input"]![1]!["content"]!.AsArray();
            var file = parts.Single(p => p!["type"]!.GetValue<string>() == "input_file")!;
            Assert.Equal("data:application/pdf;base64,AQID", file["file_data"]!.GetValue<string>());
            Assert.Contains("only the attached", parts[0]!["text"]!.GetValue<string>());
        }

        [Fact]
        public async Task A_photo_is_sent_as_an_image_and_the_grade_is_read_back()
        {
            var (provider, recorder) = Make(HttpStatusCode.OK, Answer("""{"points":2.5,"reason":"الخطوات صح بس الوحدة ناقصة"}"""));
            var grade = await provider.GradeAsync(new AiGradeRequest { QuestionText = "احسب التيار", MaxPoints = 3, Photo = [9, 9], PhotoContentType = "image/png" }, CancellationToken.None);

            Assert.Equal(2.5m, grade.Points);
            Assert.Equal("الخطوات صح بس الوحدة ناقصة", grade.Reason);
            var image = recorder.Body!["input"]![1]!["content"]!.AsArray().Single(p => p!["type"]!.GetValue<string>() == "input_image")!;
            Assert.Equal("data:image/png;base64,CQk=", image["image_url"]!.GetValue<string>());
        }

        [Theory]
        [InlineData(HttpStatusCode.TooManyRequests, "{}")]
        [InlineData(HttpStatusCode.OK, "{\"output\":[]}")]
        [InlineData(HttpStatusCode.OK, "{\"output\":[{\"type\":\"message\",\"content\":[{\"type\":\"output_text\",\"text\":\"not json\"}]}]}")]
        public async Task A_refusal_or_an_unreadable_answer_becomes_a_clear_failure(HttpStatusCode status, string body)
        {
            var (provider, _) = Make(status, body);
            await Assert.ThrowsAsync<AiUnavailableException>(() => provider.GradeAsync(new AiGradeRequest { QuestionText = "x", MaxPoints = 1, AnswerText = "y" }, CancellationToken.None));
        }

        [Fact]
        public async Task Without_a_key_nothing_is_sent()
        {
            var (provider, recorder) = Make(HttpStatusCode.OK, "{}", key: null);
            await Assert.ThrowsAsync<AiUnavailableException>(() => provider.GradeAsync(new AiGradeRequest { QuestionText = "x", MaxPoints = 1, AnswerText = "y" }, CancellationToken.None));
            Assert.Null(recorder.Request);
        }
    }
}
