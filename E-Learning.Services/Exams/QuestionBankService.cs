using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Groups;
using ELearning.Services.Abstraction;
using ELearning.Services.Admin;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Exams;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Exams
{
    // The question bank. Questions are archived, never deleted, so exams that used them keep them.
    public class QuestionBankService : IQuestionBankService
    {
        public const int MaxImageBytes = 1024 * 1024;

        private readonly IELearningDbContext _database;

        public QuestionBankService(IELearningDbContext database)
        {
            _database = database;
        }

        public async Task<PaginatedResult<QuestionDto>> ListAsync(QuestionQuery query)
        {
            var questions = _database.Questions.AsNoTracking().Where(q => !q.IsAnswerSheet && (query.IncludeArchived || !q.IsArchived));

            if (query.GradeLevel is not null)
                questions = questions.Where(q => q.GradeLevel == (GradeLevel)query.GradeLevel.Value);
            if (query.ChapterId is not null)
                questions = questions.Where(q => q.ChapterId == query.ChapterId);
            if (query.TopicId is not null)
                questions = questions.Where(q => q.TopicId == query.TopicId);
            if (query.Type is not null)
                questions = questions.Where(q => q.Type == (QuestionType)query.Type.Value);
            if (query.Difficulty is not null)
                questions = questions.Where(q => q.Difficulty == (QuestionDifficulty)query.Difficulty.Value);
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                // Lower-case both sides so "Ohm" finds "ohm". Contains is sent as a safe parameter, never pasted into SQL.
                var search = query.Search.Trim().ToLower();
                questions = questions.Where(q => q.Text.ToLower().Contains(search));
            }

            var total = await questions.CountAsync();
            var page = await questions
                .OrderByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id)
                .Skip((query.PageIndex - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToDtoExpression)
                .ToListAsync();
            return new PaginatedResult<QuestionDto>(total, query.PageSize, query.PageIndex, page);
        }

        public async Task<Result<QuestionDto>> GetAsync(int questionId)
        {
            var question = await _database.Questions.AsNoTracking().Where(q => q.Id == questionId && !q.IsAnswerSheet).Select(ToDtoExpression).FirstOrDefaultAsync();
            if (question is null)
                return ExamErrors.QuestionNotFound;
            return question;
        }

        public async Task<Result<QuestionDto>> CreateAsync(SaveQuestionRequest request)
        {
            var question = new Question();
            var error = await ApplyAsync(question, request);
            if (error is not null)
                return error;

            _database.Questions.Add(question);
            await _database.SaveChangesAsync();
            return await GetAsync(question.Id);
        }

        public async Task<Result<QuestionDto>> UpdateAsync(int questionId, SaveQuestionRequest request)
        {
            var question = await _database.Questions.Include(q => q.Choices).FirstOrDefaultAsync(q => q.Id == questionId && !q.IsAnswerSheet);
            if (question is null)
                return ExamErrors.QuestionNotFound;

            var error = await ApplyAsync(question, request);
            if (error is not null)
                return error;

            await _database.SaveChangesAsync();
            return await GetAsync(questionId);
        }

        public async Task<Result> SetArchivedAsync(int questionId, bool isArchived)
        {
            var question = await _database.Questions.FirstOrDefaultAsync(q => q.Id == questionId && !q.IsAnswerSheet);
            if (question is null)
                return ExamErrors.QuestionNotFound;

            question.IsArchived = isArchived;
            await _database.SaveChangesAsync();
            return Result.Ok();
        }

        // Only real PNG, JPEG or WebP files are kept: the type is read from the bytes, not from the file name.
        public async Task<Result<UploadedImageDto>> SaveImageAsync(byte[] data)
        {
            if (data.Length == 0 || data.Length > MaxImageBytes)
                return ExamErrors.ImageTooLarge;

            var contentType = BrandingService.DetectImageType(data);
            if (contentType is null)
                return ExamErrors.ImageType;

            var image = new QuestionImage { ContentType = contentType, Data = data };
            _database.QuestionImages.Add(image);
            await _database.SaveChangesAsync();
            return new UploadedImageDto { Id = image.Id };
        }

        public async Task<Result<QuestionImageFile>> GetImageAsync(int imageId)
        {
            var image = await _database.QuestionImages.AsNoTracking()
                .Where(i => i.Id == imageId)
                .Select(i => new QuestionImageFile { ContentType = i.ContentType, Data = i.Data })
                .FirstOrDefaultAsync();
            if (image is null)
                return ExamErrors.ImageNotFound;
            return image;
        }

        public async Task<Result<ImportPreviewDto>> PreviewImportAsync(int chapterId, Difficulty difficulty, int points, string fileName, byte[] data)
        {
            var chapter = await _database.Chapters.AsNoTracking().FirstOrDefaultAsync(c => c.Id == chapterId);
            if (chapter is null)
                return ExamErrors.ChapterNotFound;
            if (chapter.IsArchived)
                return ExamErrors.ChapterArchived;
            if (data.Length == 0 || data.Length > QuestionImport.MaxFileBytes)
                return ExamErrors.ImportFileTooLarge;

            var raw = QuestionImport.Read(fileName, data);
            if (raw is null)
                return ExamErrors.ImportFileType;
            if (raw.Count == 0)
                return ExamErrors.ImportEmpty;

            var topics = await _database.Topics.AsNoTracking().Where(t => t.ChapterId == chapterId && !t.IsArchived).Select(t => new { t.Id, t.Name }).ToListAsync();
            var preview = new ImportPreviewDto { Truncated = raw.Count > QuestionImport.MaxQuestions };
            foreach (var item in raw.Take(QuestionImport.MaxQuestions))
            {
                var converted = QuestionImport.Convert(item, chapterId, difficulty, points);
                var row = new ImportedQuestionDto
                {
                    Row = item.Row,
                    Text = item.Text.Trim(),
                    Type = converted.Request?.Type ?? QuestionImport.ParseType(item.TypeText),
                    TopicName = converted.Topic,
                    Problems = converted.Problems,
                };
                if (converted.Topic is not null)
                {
                    var topic = topics.FirstOrDefault(t => QuestionImport.Normalize(t.Name) == QuestionImport.Normalize(converted.Topic));
                    if (topic is null)
                        row.Problems.Add("TopicUnknown");
                    else if (converted.Request is not null)
                        converted.Request.TopicId = topic.Id;
                }
                row.Question = row.Problems.Count == 0 ? converted.Request : null;
                preview.Rows.Add(row);
            }
            preview.Ready = preview.Rows.Count(r => r.Question is not null);
            return preview;
        }

        public byte[] ImportTemplate(bool word)
        {
            return word ? QuestionImport.WordTemplate() : QuestionImport.ExcelTemplate();
        }

        // All or nothing: one problem and no question of the list is saved.
        public async Task<Result<ImportResultDto>> ImportAsync(ImportQuestionsRequest request)
        {
            var questions = new List<Question>();
            for (var index = 0; index < request.Questions.Count; index++)
            {
                var item = request.Questions[index];
                if (string.IsNullOrWhiteSpace(item.Text) || item.Text.Trim().Length < 2 || item.Points is < 1 or > 100)
                    return ExamErrors.ImportRow(index + 1);
                var question = new Question();
                var error = await ApplyAsync(question, item);
                if (error is not null)
                    return error;
                questions.Add(question);
            }
            _database.Questions.AddRange(questions);
            await _database.SaveChangesAsync();
            return new ImportResultDto { Created = questions.Count };
        }

        // Checks the request and copies it onto the question. Returns the first problem found, or null.
        private async Task<Error?> ApplyAsync(Question question, SaveQuestionRequest request)
        {
            var chapter = await _database.Chapters.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.ChapterId);
            if (chapter is null)
                return ExamErrors.ChapterNotFound;
            if (chapter.IsArchived && chapter.Id != question.ChapterId)
                return ExamErrors.ChapterArchived;

            if (request.TopicId is not null)
            {
                var topic = await _database.Topics.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TopicId);
                if (topic is null)
                    return ExamErrors.TopicNotFound;
                if (topic.ChapterId != chapter.Id)
                    return ExamErrors.TopicOtherChapter;
                if (topic.IsArchived && topic.Id != question.TopicId)
                    return ExamErrors.TopicArchived;
            }

            if (request.ImageId is not null && !await _database.QuestionImages.AnyAsync(i => i.Id == request.ImageId))
                return ExamErrors.ImageNotFound;

            var type = (QuestionType)request.Type;
            var choiceError = CheckAnswers(type, request);
            if (choiceError is not null)
                return choiceError;

            question.GradeLevel = chapter.GradeLevel;
            question.ChapterId = chapter.Id;
            question.TopicId = request.TopicId;
            question.Type = type;
            question.Difficulty = (QuestionDifficulty)request.Difficulty;
            question.Text = request.Text.Trim();
            question.ImageId = request.ImageId;
            question.Points = request.Points;
            question.CorrectAnswer = type == QuestionType.TrueFalse ? request.CorrectAnswer : null;
            question.ModelAnswer = type is QuestionType.Written or QuestionType.Photo && !string.IsNullOrWhiteSpace(request.ModelAnswer)
                ? request.ModelAnswer.Trim()
                : null;

            // Choices are replaced as a whole: simpler than matching old and new ones, and the order is the teacher's.
            question.Choices.Clear();
            if (type == QuestionType.MultipleChoice)
            {
                var order = 1;
                foreach (var choice in request.Choices)
                    question.Choices.Add(new QuestionChoice { Text = choice.Text.Trim(), IsCorrect = choice.IsCorrect, SortOrder = order++ });
            }
            return null;
        }

        // The rules of each question type (public so the unit tests can check them without a database).
        public static Error? CheckAnswers(QuestionType type, SaveQuestionRequest request)
        {
            if (type == QuestionType.TrueFalse && request.CorrectAnswer is null)
                return ExamErrors.TrueFalseAnswerNeeded;

            if (type != QuestionType.MultipleChoice)
                return null;

            var choices = request.Choices;
            if (choices.Count < 2 || choices.Count > 6 || choices.Count(c => c.IsCorrect) != 1)
                return ExamErrors.ChoicesNeeded;
            if (choices.Any(c => string.IsNullOrWhiteSpace(c.Text) || c.Text.Trim().Length > 1000))
                return ExamErrors.ChoiceEmpty;
            if (choices.Select(c => c.Text.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != choices.Count)
                return ExamErrors.ChoicesRepeated;
            return null;
        }

        private static readonly System.Linq.Expressions.Expression<Func<Question, QuestionDto>> ToDtoExpression = q => new QuestionDto
        {
            Id = q.Id,
            GradeLevel = (int)q.GradeLevel,
            ChapterId = q.ChapterId ?? 0,
            ChapterName = q.Chapter != null ? q.Chapter.Name : "",
            TopicId = q.TopicId,
            TopicName = q.Topic != null ? q.Topic.Name : null,
            Type = (QuestionKind)q.Type,
            Difficulty = (Difficulty)q.Difficulty,
            Text = q.Text,
            ImageId = q.ImageId,
            CorrectAnswer = q.CorrectAnswer,
            ModelAnswer = q.ModelAnswer,
            Points = q.Points,
            IsArchived = q.IsArchived,
            CreatedAt = q.CreatedAt,
            Choices = q.Choices.OrderBy(c => c.SortOrder).Select(c => new QuestionChoiceDto { Text = c.Text, IsCorrect = c.IsCorrect }).ToList(),
        };
    }
}
