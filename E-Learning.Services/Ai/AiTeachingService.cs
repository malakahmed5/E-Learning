using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Groups;
using ELearning.Services.Abstraction;
using ELearning.Services.Exams;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Ai;
using ELearning.Shared.DTOs.Exams;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ELearning.Services.Ai
{
    public static class AiTeachingErrors
    {
        public static Error Unavailable => Error.Conflict("Ai.Unavailable", "The AI service is not answering right now. Nothing was taken from the package. Try again later.");
        public static Error NothingGenerated => Error.Conflict("Ai.NothingGenerated", "The AI did not write usable questions this time. Nothing was taken from the package. Try again.");
        public static Error MaterialTooLarge => Error.Validation("Ai.MaterialTooLarge", "The material must be a PDF smaller than 20 MB.");
        public static Error MaterialType => Error.Validation("Ai.MaterialType", "Only PDF files are accepted.");
        public static Error MaterialNotFound => Error.NotFound("Ai.MaterialNotFound", "This chapter has no material.");
        public static Error AnswerNotFound => Error.NotFound("Ai.AnswerNotFound", "This answer was not found.");
        public static Error NotForAi => Error.Validation("Ai.NotForAi", "Only written answers and photos are graded with AI. Choices are graded automatically.");
        public static Error EmptyAnswer => Error.Validation("Ai.EmptyAnswer", "The student did not answer this question.");
    }

    // Module 6 (docs/13: A9, A10): the teacher's material per chapter, AI question writing, and AI grade suggestions.
    // Every use takes from the teacher's month first and is given back when the AI fails.
    public class AiTeachingService : IAiTeachingService
    {
        public const int MaxMaterialBytes = 20 * 1024 * 1024;

        private readonly IELearningDbContext _database;
        private readonly AiQuotaService _quota;
        private readonly IAiProvider _ai;
        private readonly ILogger<AiTeachingService> _logger;

        public AiTeachingService(IELearningDbContext database, AiQuotaService quota, IAiProvider ai, ILogger<AiTeachingService> logger)
        {
            _database = database;
            _quota = quota;
            _ai = ai;
            _logger = logger;
        }

        // ---------- The teacher's material (one PDF per chapter) ----------

        public async Task<Result<ChapterMaterialDto>> SaveMaterialAsync(int chapterId, string fileName, byte[] data)
        {
            if (!await _database.Chapters.AnyAsync(c => c.Id == chapterId))
                return ExamErrors.ChapterNotFound;
            if (data.Length == 0 || data.Length > MaxMaterialBytes)
                return AiTeachingErrors.MaterialTooLarge;
            if (!AnswerSheet.IsPdf(data))
                return AiTeachingErrors.MaterialType;

            var name = Path.GetFileName(fileName ?? "").Trim();
            if (name.Length == 0)
                name = "material.pdf";
            if (name.Length > 200)
                name = name[^200..];

            var material = await _database.ChapterMaterials.FirstOrDefaultAsync(m => m.ChapterId == chapterId);
            if (material is null)
            {
                material = new ChapterMaterial { ChapterId = chapterId };
                _database.ChapterMaterials.Add(material);
            }
            material.FileName = name;
            material.Data = data;
            material.SizeBytes = data.Length;
            await _database.SaveChangesAsync();
            return (await GetMaterialInfoAsync(chapterId)).Value;
        }

        public async Task<Result<ChapterMaterialDto>> GetMaterialInfoAsync(int chapterId)
        {
            var info = await _database.ChapterMaterials.AsNoTracking()
                .Where(m => m.ChapterId == chapterId)
                .Select(m => new ChapterMaterialDto { ChapterId = m.ChapterId, FileName = m.FileName, SizeBytes = m.SizeBytes, UploadedAt = m.UpdatedAt ?? m.CreatedAt })
                .FirstOrDefaultAsync();
            if (info is null)
                return AiTeachingErrors.MaterialNotFound;
            return info;
        }

        public async Task<Result<ExamPaperFile>> GetMaterialFileAsync(int chapterId)
        {
            var file = await _database.ChapterMaterials.AsNoTracking()
                .Where(m => m.ChapterId == chapterId)
                .Select(m => new ExamPaperFile { FileName = m.FileName, Data = m.Data })
                .FirstOrDefaultAsync();
            if (file is null)
                return AiTeachingErrors.MaterialNotFound;
            return file;
        }

        public async Task<Result> DeleteMaterialAsync(int chapterId)
        {
            var material = await _database.ChapterMaterials.FirstOrDefaultAsync(m => m.ChapterId == chapterId);
            if (material is null)
                return AiTeachingErrors.MaterialNotFound;
            _database.ChapterMaterials.Remove(material);
            await _database.SaveChangesAsync();
            return Result.Ok();
        }

        // ---------- Writing questions (A9, E2) ----------

        // The answer has the same shape as a Word/Excel import preview, so the teacher picks and saves
        // the questions with the same screen and the same "save the kept ones" call.
        public async Task<Result<ImportPreviewDto>> GenerateAsync(GenerateQuestionsRequest request)
        {
            var chapter = await _database.Chapters.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.ChapterId);
            if (chapter is null)
                return ExamErrors.ChapterNotFound;
            if (chapter.IsArchived)
                return ExamErrors.ChapterArchived;
            string? topicName = null;
            if (request.TopicId is not null)
            {
                topicName = await _database.Topics.AsNoTracking().Where(t => t.Id == request.TopicId && t.ChapterId == chapter.Id).Select(t => t.Name).FirstOrDefaultAsync();
                if (topicName is null)
                    return ExamErrors.TopicOtherChapter;
            }

            // A photo answer is something the student does; the AI writes it as a written question.
            if (request.Type == QuestionKind.Photo)
                request.Type = QuestionKind.Written;

            var taken = await _quota.TakeAsync(AiUsageKind.GenerateQuestions, request.Count);
            if (taken.IsFailure)
                return taken.Errors[0];

            var material = await _database.ChapterMaterials.AsNoTracking().Where(m => m.ChapterId == chapter.Id).Select(m => new { m.FileName, m.Data }).FirstOrDefaultAsync();
            List<AiGeneratedQuestion> generated;
            try
            {
                generated = await _ai.GenerateQuestionsAsync(new AiGenerateRequest
                {
                    GradeName = GradeName(chapter.GradeLevel),
                    ChapterName = chapter.Name,
                    TopicName = topicName,
                    Count = request.Count,
                    Types = request.Type?.ToString() ?? "Mixed",
                    Difficulty = request.Difficulty.ToString(),
                    MaterialPdf = material?.Data,
                    MaterialFileName = material?.FileName,
                    Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                }, CancellationToken.None);
            }
            catch (AiUnavailableException exception)
            {
                _logger.LogWarning("AI question writing failed: {Reason}", exception.Message);
                await _quota.GiveBackAsync(taken.Value, request.Count);
                return AiTeachingErrors.Unavailable;
            }

            var preview = new ImportPreviewDto();
            var row = 1;
            foreach (var question in generated.Take(request.Count))
            {
                var converted = ToRequest(question, chapter.Id, request.TopicId, request.Difficulty);
                preview.Rows.Add(new ImportedQuestionDto
                {
                    Row = row++,
                    Text = question.Text.Trim(),
                    Type = converted.Request?.Type,
                    TopicName = topicName,
                    Question = converted.Problems.Count == 0 ? converted.Request : null,
                    Problems = converted.Problems,
                });
            }
            preview.Ready = preview.Rows.Count(r => r.Question is not null);

            // Only the usable questions are counted (A2: the teacher pays for what they can keep).
            var unused = request.Count - preview.Ready;
            if (unused > 0)
                await _quota.GiveBackAsync(taken.Value, unused);
            if (preview.Ready == 0)
                return AiTeachingErrors.NothingGenerated;
            return preview;
        }

        private static QuestionImport.Converted ToRequest(AiGeneratedQuestion question, int chapterId, int? topicId, Difficulty difficulty)
        {
            // The same checks as an imported question.
            var raw = new QuestionImport.RawQuestion
            {
                TypeText = question.Type switch { "TrueFalse" => "2", "Written" => "3", _ => "1" },
                Text = question.Text,
                Choices = question.Type == "MultipleChoice" ? question.Choices : [],
                Answer = question.Type switch
                {
                    "MultipleChoice" => question.CorrectChoice?.ToString(),
                    "TrueFalse" => question.CorrectAnswer is null ? null : question.CorrectAnswer.Value ? "صح" : "غلط",
                    _ => null,
                },
                ModelAnswer = question.ModelAnswer,
            };
            var converted = QuestionImport.Convert(raw, chapterId, difficulty, 1);
            if (converted.Request is not null)
                converted.Request.TopicId = topicId;
            return converted;
        }

        private static string GradeName(GradeLevel grade) => grade switch
        {
            GradeLevel.FirstPreparatory => "first year of preparatory school (الصف الأول الإعدادي)",
            GradeLevel.SecondPreparatory => "second year of preparatory school (الصف الثاني الإعدادي)",
            GradeLevel.ThirdPreparatory => "third year of preparatory school (الصف الثالث الإعدادي)",
            GradeLevel.FirstSecondary => "first year of secondary school (الصف الأول الثانوي)",
            GradeLevel.SecondSecondary => "second year of secondary school (الصف الثاني الثانوي)",
            _ => "third year of secondary school, Thanaweya Amma (الصف الثالث الثانوي)",
        };

        // ---------- Grade suggestions (A10) ----------

        public async Task<Result<AiSuggestionDto>> SuggestHomeworkAsync(int answerId)
        {
            var answer = await _database.HomeworkAnswers.Include(a => a.Question).Include(a => a.Photo)
                .Include(a => a.Submission).ThenInclude(s => s.Target)
                .FirstOrDefaultAsync(a => a.Id == answerId);
            if (answer is null)
                return AiTeachingErrors.AnswerNotFound;
            var points = await _database.HomeworkQuestions.Where(q => q.HomeworkId == answer.Submission.Target.HomeworkId && q.QuestionId == answer.QuestionId).Select(q => q.Points).FirstOrDefaultAsync();
            var result = await SuggestAsync(answer.Question, points, answer.Text, answer.Photo?.Data, answer.Photo?.ContentType);
            if (result.IsFailure)
                return result.Errors[0];
            answer.AiPoints = result.Value.Points;
            answer.AiReason = result.Value.Reason;
            await _database.SaveChangesAsync();
            return new AiSuggestionDto { AnswerId = answerId, Points = result.Value.Points, Reason = result.Value.Reason, MaxPoints = points };
        }

        public async Task<Result<AiSuggestionDto>> SuggestExamAsync(int answerId)
        {
            var answer = await _database.ExamAttemptQuestions.Include(a => a.Question).Include(a => a.Photo).FirstOrDefaultAsync(a => a.Id == answerId);
            if (answer is null)
                return AiTeachingErrors.AnswerNotFound;
            var result = await SuggestAsync(answer.Question, answer.Points, answer.Text, answer.Photo?.Data, answer.Photo?.ContentType);
            if (result.IsFailure)
                return result.Errors[0];
            answer.AiPoints = result.Value.Points;
            answer.AiReason = result.Value.Reason;
            await _database.SaveChangesAsync();
            return new AiSuggestionDto { AnswerId = answerId, Points = result.Value.Points, Reason = result.Value.Reason, MaxPoints = answer.Points };
        }

        private async Task<Result<AiGradeResult>> SuggestAsync(Question question, int maxPoints, string? text, byte[]? photo, string? photoType)
        {
            if (question.Type is not (QuestionType.Written or QuestionType.Photo))
                return AiTeachingErrors.NotForAi;
            if (string.IsNullOrWhiteSpace(text) && photo is null)
                return AiTeachingErrors.EmptyAnswer;

            var kind = photo is null ? AiUsageKind.GradeWritten : AiUsageKind.GradePhoto;
            var taken = await _quota.TakeAsync(kind, 1);
            if (taken.IsFailure)
                return taken.Errors[0];
            try
            {
                var grade = await _ai.GradeAsync(new AiGradeRequest
                {
                    QuestionText = question.Text,
                    ModelAnswer = question.ModelAnswer,
                    MaxPoints = maxPoints,
                    AnswerText = text,
                    Photo = photo,
                    PhotoContentType = photoType,
                }, CancellationToken.None);
                // Never more than the question is worth; halves at most (like a teacher's marks).
                grade.Points = Math.Clamp(Math.Round(grade.Points * 2, MidpointRounding.AwayFromZero) / 2, 0, maxPoints);
                grade.Reason = grade.Reason.Length > 2000 ? grade.Reason[..2000] : grade.Reason.Trim();
                return grade;
            }
            catch (AiUnavailableException exception)
            {
                _logger.LogWarning("AI grading failed: {Reason}", exception.Message);
                await _quota.GiveBackAsync(taken.Value, 1);
                return AiTeachingErrors.Unavailable;
            }
        }
    }
}
