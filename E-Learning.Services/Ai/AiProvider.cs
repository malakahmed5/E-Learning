using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace ELearning.Services.Ai
{
    // Module 6 (docs/13: A1): the AI service. OpenAI for real use; "Fake" for development and tests
    // (no key, no cost, always the same answers). The rest of the platform only sees IAiProvider.
    public class AiOptions
    {
        // "OpenAI" or "Fake".
        public string Provider { get; set; } = "Fake";
        // Secret. Only in appsettings.Development.json or the server's environment, never in git.
        public string? ApiKey { get; set; }
        public string Model { get; set; } = "gpt-4.1-mini";
        public string BaseUrl { get; set; } = "https://api.openai.com/v1/";
        public int TimeoutSeconds { get; set; } = 90;
    }

    public class AiGeneratedQuestion
    {
        // "MultipleChoice", "TrueFalse", "Written".
        public string Type { get; set; } = "MultipleChoice";
        public string Text { get; set; } = "";
        public List<string> Choices { get; set; } = [];
        // 1-based for multiple choice.
        public int? CorrectChoice { get; set; }
        public bool? CorrectAnswer { get; set; }
        public string? ModelAnswer { get; set; }
    }

    public class AiGenerateRequest
    {
        public string GradeName { get; set; } = "";
        public string ChapterName { get; set; } = "";
        public string? TopicName { get; set; }
        public int Count { get; set; }
        // "MultipleChoice", "TrueFalse", "Written", or "Mixed".
        public string Types { get; set; } = "Mixed";
        public string Difficulty { get; set; } = "Medium";
        // The teacher's booklet for the chapter, when there is one (A9).
        public byte[]? MaterialPdf { get; set; }
        public string? MaterialFileName { get; set; }
        public string? Notes { get; set; }
    }

    public class AiGradeRequest
    {
        public string QuestionText { get; set; } = "";
        public string? ModelAnswer { get; set; }
        public int MaxPoints { get; set; }
        public string? AnswerText { get; set; }
        // A photo of the handwritten solution.
        public byte[]? Photo { get; set; }
        public string? PhotoContentType { get; set; }
    }

    public class AiGradeResult
    {
        public decimal Points { get; set; }
        public string Reason { get; set; } = "";
    }

    // A conversation: instructions for the AI, an optional PDF (the teacher's booklet) and the messages so far.
    public class AiChatRequest
    {
        public string Instructions { get; set; } = "";
        public byte[]? Pdf { get; set; }
        public string? PdfName { get; set; }
        public List<(bool FromUser, string Text)> Messages { get; set; } = [];
    }

    public class AiUnavailableException(string message) : Exception(message);

    public interface IAiProvider
    {
        Task<List<AiGeneratedQuestion>> GenerateQuestionsAsync(AiGenerateRequest request, CancellationToken cancellationToken);
        Task<AiGradeResult> GradeAsync(AiGradeRequest request, CancellationToken cancellationToken);
        Task<string> ChatAsync(AiChatRequest request, CancellationToken cancellationToken);
    }

    // Always the same, so tests can check exact results.
    public class FakeAiProvider : IAiProvider
    {
        public Task<List<AiGeneratedQuestion>> GenerateQuestionsAsync(AiGenerateRequest request, CancellationToken cancellationToken)
        {
            // Tests use this to check that a failed call gives the units back.
            if (request.Notes == "#fail")
                throw new AiUnavailableException("Fake failure.");
            var list = new List<AiGeneratedQuestion>();
            for (var index = 1; index <= request.Count; index++)
            {
                var kind = request.Types == "Mixed" ? (index % 3) switch { 1 => "MultipleChoice", 2 => "TrueFalse", _ => "Written" } : request.Types;
                var about = request.TopicName ?? request.ChapterName;
                list.Add(kind switch
                {
                    "TrueFalse" => new AiGeneratedQuestion { Type = kind, Text = $"عبارة {index} عن {about}", CorrectAnswer = index % 2 == 0 },
                    "Written" => new AiGeneratedQuestion { Type = kind, Text = $"اشرح النقطة {index} في {about}", ModelAnswer = $"إجابة نموذجية {index}" },
                    _ => new AiGeneratedQuestion { Type = "MultipleChoice", Text = $"سؤال {index} عن {about}", Choices = ["الاختيار الأول", "الاختيار التاني", "الاختيار التالت", "الاختيار الرابع"], CorrectChoice = (index % 4) + 1 },
                });
            }
            return Task.FromResult(list);
        }

        public Task<string> ChatAsync(AiChatRequest request, CancellationToken cancellationToken)
        {
            var last = request.Messages.LastOrDefault(m => m.FromUser).Text ?? "";
            if (last.Contains("#fail"))
                throw new AiUnavailableException("Fake failure.");
            var source = request.Pdf is null ? "" : $" (من {request.PdfName})";
            return Task.FromResult($"إجابة تجريبية{source} على: {last}");
        }

        // Full marks when the answer contains the model answer, half when there is an answer, zero when empty.
        public Task<AiGradeResult> GradeAsync(AiGradeRequest request, CancellationToken cancellationToken)
        {
            if (request.Photo is not null)
                return Task.FromResult(new AiGradeResult { Points = request.MaxPoints / 2m, Reason = "قراءة تجريبية للصورة: نص الدرجة." });
            var answer = request.AnswerText?.Trim() ?? "";
            if (answer.Length == 0)
                return Task.FromResult(new AiGradeResult { Points = 0, Reason = "مفيش إجابة." });
            if (!string.IsNullOrWhiteSpace(request.ModelAnswer) && answer.Contains(request.ModelAnswer.Trim(), StringComparison.OrdinalIgnoreCase))
                return Task.FromResult(new AiGradeResult { Points = request.MaxPoints, Reason = "الإجابة فيها الإجابة النموذجية كاملة." });
            return Task.FromResult(new AiGradeResult { Points = request.MaxPoints / 2m, Reason = "الإجابة ناقصة مقارنة بالإجابة النموذجية." });
        }
    }

    // OpenAI's Responses API with a JSON schema, so the answer always has the shape we read.
    public class OpenAiProvider : IAiProvider
    {
        private readonly HttpClient _http;
        private readonly AiOptions _options;

        public OpenAiProvider(HttpClient http, IOptions<AiOptions> options)
        {
            _http = http;
            _options = options.Value;
        }

        private const string Teacher = "You help an Egyptian school teacher. Write in the language of the material (Arabic unless the subject is taught in English). " +
                                       "Equations go in LaTeX between \\( and \\).";

        public async Task<List<AiGeneratedQuestion>> GenerateQuestionsAsync(AiGenerateRequest request, CancellationToken cancellationToken)
        {
            var prompt = new StringBuilder();
            prompt.AppendLine($"Write {request.Count} exam questions for {request.GradeName}, chapter \"{request.ChapterName}\"" + (request.TopicName is null ? "." : $", topic \"{request.TopicName}\"."));
            prompt.AppendLine($"Difficulty: {request.Difficulty}. Types: {(request.Types == "Mixed" ? "a mix of MultipleChoice, TrueFalse and Written" : request.Types)}.");
            prompt.AppendLine(request.MaterialPdf is null
                ? "Follow the Egyptian national curriculum for this year."
                : "Use only the attached teacher's material; do not ask about anything that is not in it.");
            prompt.AppendLine("MultipleChoice: 4 different choices, exactly one right (correctChoice is 1-4). TrueFalse: correctAnswer. Written: a short modelAnswer for the grader.");
            if (!string.IsNullOrWhiteSpace(request.Notes))
                prompt.AppendLine("Teacher's notes: " + request.Notes);

            var content = new JsonArray { new JsonObject { ["type"] = "input_text", ["text"] = prompt.ToString() } };
            if (request.MaterialPdf is not null)
            {
                content.Add(new JsonObject
                {
                    ["type"] = "input_file",
                    ["filename"] = request.MaterialFileName ?? "material.pdf",
                    ["file_data"] = "data:application/pdf;base64," + Convert.ToBase64String(request.MaterialPdf),
                });
            }

            var schema = JsonNode.Parse("""
            {
              "type": "object", "additionalProperties": false, "required": ["questions"],
              "properties": { "questions": { "type": "array", "items": {
                "type": "object", "additionalProperties": false,
                "required": ["type", "text", "choices", "correctChoice", "correctAnswer", "modelAnswer"],
                "properties": {
                  "type": { "type": "string", "enum": ["MultipleChoice", "TrueFalse", "Written"] },
                  "text": { "type": "string" },
                  "choices": { "type": "array", "items": { "type": "string" } },
                  "correctChoice": { "type": ["integer", "null"] },
                  "correctAnswer": { "type": ["boolean", "null"] },
                  "modelAnswer": { "type": ["string", "null"] }
                } } } }
            }
            """)!;

            var json = await AskAsync(content, "questions", schema, cancellationToken);
            var questions = json["questions"]?.AsArray() ?? [];
            return questions.Select(q => new AiGeneratedQuestion
            {
                Type = q?["type"]?.GetValue<string>() ?? "Written",
                Text = q?["text"]?.GetValue<string>() ?? "",
                Choices = q?["choices"]?.AsArray().Select(c => c?.GetValue<string>() ?? "").ToList() ?? [],
                CorrectChoice = q?["correctChoice"]?.GetValue<int?>(),
                CorrectAnswer = q?["correctAnswer"]?.GetValue<bool?>(),
                ModelAnswer = q?["modelAnswer"]?.GetValue<string?>(),
            }).ToList();
        }

        public async Task<AiGradeResult> GradeAsync(AiGradeRequest request, CancellationToken cancellationToken)
        {
            var prompt = new StringBuilder();
            prompt.AppendLine($"Grade a student's answer out of {request.MaxPoints} marks. Be fair, like an Egyptian teacher: give part marks for partly right work.");
            prompt.AppendLine("Question: " + request.QuestionText);
            if (!string.IsNullOrWhiteSpace(request.ModelAnswer))
                prompt.AppendLine("Model answer: " + request.ModelAnswer);
            prompt.AppendLine(request.Photo is null ? "Student's answer: " + (request.AnswerText ?? "") : "The student's handwritten solution is in the photo.");
            prompt.AppendLine("Give points (0 to the maximum, halves allowed) and a short reason in Arabic for the teacher.");

            var content = new JsonArray { new JsonObject { ["type"] = "input_text", ["text"] = prompt.ToString() } };
            if (request.Photo is not null)
            {
                content.Add(new JsonObject
                {
                    ["type"] = "input_image",
                    ["image_url"] = $"data:{request.PhotoContentType ?? "image/jpeg"};base64," + Convert.ToBase64String(request.Photo),
                });
            }
            var schema = JsonNode.Parse("""
            { "type": "object", "additionalProperties": false, "required": ["points", "reason"],
              "properties": { "points": { "type": "number" }, "reason": { "type": "string" } } }
            """)!;

            var json = await AskAsync(content, "grade", schema, cancellationToken);
            return new AiGradeResult
            {
                Points = json["points"]?.GetValue<decimal>() ?? 0,
                Reason = json["reason"]?.GetValue<string>() ?? "",
            };
        }

        public async Task<string> ChatAsync(AiChatRequest request, CancellationToken cancellationToken)
        {
            var input = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = Teacher + " " + request.Instructions } };
            var first = true;
            foreach (var (fromUser, text) in request.Messages)
            {
                if (fromUser && first && request.Pdf is not null)
                {
                    // The booklet goes with the first question of the conversation.
                    input.Add(new JsonObject
                    {
                        ["role"] = "user",
                        ["content"] = new JsonArray
                        {
                            new JsonObject { ["type"] = "input_file", ["filename"] = request.PdfName ?? "material.pdf", ["file_data"] = "data:application/pdf;base64," + Convert.ToBase64String(request.Pdf) },
                            new JsonObject { ["type"] = "input_text", ["text"] = text },
                        },
                    });
                }
                else
                {
                    input.Add(new JsonObject { ["role"] = fromUser ? "user" : "assistant", ["content"] = text });
                }
                if (fromUser)
                    first = false;
            }
            var root = await SendAsync(new JsonObject { ["model"] = _options.Model, ["input"] = input }, cancellationToken);
            return ReadText(root) ?? throw new AiUnavailableException("The AI service gave no answer.");
        }

        private async Task<JsonNode> AskAsync(JsonArray content, string name, JsonNode schema, CancellationToken cancellationToken)
        {
            var body = new JsonObject
            {
                ["model"] = _options.Model,
                ["input"] = new JsonArray
                {
                    new JsonObject { ["role"] = "system", ["content"] = Teacher },
                    new JsonObject { ["role"] = "user", ["content"] = content },
                },
                ["text"] = new JsonObject
                {
                    ["format"] = new JsonObject { ["type"] = "json_schema", ["name"] = name, ["strict"] = true, ["schema"] = schema },
                },
            };

            var root = await SendAsync(body, cancellationToken);
            var output = ReadText(root);
            if (output is null)
                throw new AiUnavailableException("The AI service gave no answer.");
            try
            {
                return JsonNode.Parse(output) ?? throw new AiUnavailableException("The AI answer was empty.");
            }
            catch (JsonException)
            {
                throw new AiUnavailableException("The AI answer could not be read.");
            }
        }

        // The answer is in output[] → a "message" → content[] → "output_text".
        private static string? ReadText(JsonNode? root)
        {
            return root?["output"]?.AsArray()
                .Where(item => item?["type"]?.GetValue<string>() == "message")
                .SelectMany(item => item?["content"]?.AsArray() ?? [])
                .FirstOrDefault(part => part?["type"]?.GetValue<string>() == "output_text")?["text"]?.GetValue<string>();
        }

        private async Task<JsonNode?> SendAsync(JsonObject body, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_options.ApiKey))
                throw new AiUnavailableException("Ai:ApiKey is missing.");

            using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(_options.BaseUrl), "responses"));
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
            message.Content = JsonContent.Create(body);
            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(message, cancellationToken);
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
            {
                throw new AiUnavailableException("The AI service did not answer: " + exception.Message);
            }
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new AiUnavailableException($"The AI service answered {(int)response.StatusCode}.");
            try
            {
                return JsonNode.Parse(text);
            }
            catch (JsonException)
            {
                throw new AiUnavailableException("The AI answer could not be read.");
            }
        }
    }
}
