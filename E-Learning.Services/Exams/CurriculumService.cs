using ELearning.Core.Contracts;
using ELearning.Core.Entities.Exams;
using ELearning.Core.Entities.Groups;
using ELearning.Services.Abstraction;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Exams;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Exams
{
    // The teacher's chapters and topics, per school year. Archived, never deleted,
    // so questions and past exams keep where they came from.
    public class CurriculumService : ICurriculumService
    {
        private readonly IELearningDbContext _database;

        public CurriculumService(IELearningDbContext database)
        {
            _database = database;
        }

        public async Task<List<ChapterDto>> ListAsync(int gradeLevel, bool includeArchived)
        {
            var grade = (GradeLevel)gradeLevel;
            var chapters = await _database.Chapters
                .AsNoTracking()
                .Where(c => c.GradeLevel == grade && (includeArchived || !c.IsArchived))
                .OrderBy(c => c.IsArchived).ThenBy(c => c.SortOrder).ThenBy(c => c.Id)
                .Select(c => new ChapterDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    GradeLevel = (int)c.GradeLevel,
                    SortOrder = c.SortOrder,
                    IsArchived = c.IsArchived,
                    QuestionCount = _database.Questions.Count(q => q.ChapterId == c.Id && !q.IsArchived),
                    Topics = c.Topics
                        .Where(t => includeArchived || !t.IsArchived)
                        .OrderBy(t => t.IsArchived).ThenBy(t => t.SortOrder).ThenBy(t => t.Id)
                        .Select(t => new TopicDto
                        {
                            Id = t.Id,
                            Name = t.Name,
                            SortOrder = t.SortOrder,
                            IsArchived = t.IsArchived,
                            QuestionCount = _database.Questions.Count(q => q.TopicId == t.Id && !q.IsArchived),
                        })
                        .ToList(),
                })
                .ToListAsync();
            return chapters;
        }

        public async Task<Result<ChapterDto>> CreateChapterAsync(CreateChapterRequest request)
        {
            var grade = (GradeLevel)request.GradeLevel;
            var name = request.Name.Trim();
            if (await ChapterNameTakenAsync(grade, name, exceptId: null))
                return ExamErrors.ChapterNameTaken;

            // A new chapter goes to the end of the year's list.
            var last = await _database.Chapters.Where(c => c.GradeLevel == grade).MaxAsync(c => (int?)c.SortOrder) ?? 0;
            var chapter = new Chapter { Name = name, GradeLevel = grade, SortOrder = last + 1 };
            _database.Chapters.Add(chapter);

            // Two people adding the same name at the same moment: the unique index stops the second one.
            if (!await TrySaveAsync())
                return ExamErrors.ChapterNameTaken;
            return await GetChapterAsync(chapter.Id);
        }

        public async Task<Result<ChapterDto>> RenameChapterAsync(int chapterId, RenameRequest request)
        {
            var chapter = await _database.Chapters.FirstOrDefaultAsync(c => c.Id == chapterId);
            if (chapter is null)
                return ExamErrors.ChapterNotFound;

            var name = request.Name.Trim();
            if (!chapter.IsArchived && await ChapterNameTakenAsync(chapter.GradeLevel, name, chapterId))
                return ExamErrors.ChapterNameTaken;

            chapter.Name = name;
            if (!await TrySaveAsync())
                return ExamErrors.ChapterNameTaken;
            return await GetChapterAsync(chapterId);
        }

        public async Task<Result> MoveChapterAsync(int chapterId, int direction)
        {
            var chapter = await _database.Chapters.FirstOrDefaultAsync(c => c.Id == chapterId);
            if (chapter is null)
                return ExamErrors.ChapterNotFound;

            var siblings = await _database.Chapters
                .Where(c => c.GradeLevel == chapter.GradeLevel && !c.IsArchived)
                .OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
                .ToListAsync();
            Swap(siblings, chapter, direction, (c, order) => c.SortOrder = order);
            await _database.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<Result> SetChapterArchivedAsync(int chapterId, bool isArchived)
        {
            var chapter = await _database.Chapters.FirstOrDefaultAsync(c => c.Id == chapterId);
            if (chapter is null)
                return ExamErrors.ChapterNotFound;

            // Bringing a chapter back must not give the year two chapters with the same name.
            if (!isArchived && chapter.IsArchived && await ChapterNameTakenAsync(chapter.GradeLevel, chapter.Name, chapterId))
                return ExamErrors.ChapterNameTaken;

            chapter.IsArchived = isArchived;
            if (!await TrySaveAsync())
                return ExamErrors.ChapterNameTaken;
            return Result.Ok();
        }

        public async Task<Result<ChapterDto>> AddTopicAsync(int chapterId, SaveTopicRequest request)
        {
            var chapter = await _database.Chapters.FirstOrDefaultAsync(c => c.Id == chapterId);
            if (chapter is null)
                return ExamErrors.ChapterNotFound;
            if (chapter.IsArchived)
                return ExamErrors.ChapterArchived;

            var name = request.Name.Trim();
            if (await TopicNameTakenAsync(chapterId, name, exceptId: null))
                return ExamErrors.TopicNameTaken;

            var last = await _database.Topics.Where(t => t.ChapterId == chapterId).MaxAsync(t => (int?)t.SortOrder) ?? 0;
            _database.Topics.Add(new Topic { ChapterId = chapterId, Name = name, SortOrder = last + 1 });

            if (!await TrySaveAsync())
                return ExamErrors.TopicNameTaken;
            return await GetChapterAsync(chapterId);
        }

        public async Task<Result<ChapterDto>> RenameTopicAsync(int topicId, SaveTopicRequest request)
        {
            var topic = await _database.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic is null)
                return ExamErrors.TopicNotFound;

            var name = request.Name.Trim();
            if (!topic.IsArchived && await TopicNameTakenAsync(topic.ChapterId, name, topicId))
                return ExamErrors.TopicNameTaken;

            topic.Name = name;
            if (!await TrySaveAsync())
                return ExamErrors.TopicNameTaken;
            return await GetChapterAsync(topic.ChapterId);
        }

        public async Task<Result> MoveTopicAsync(int topicId, int direction)
        {
            var topic = await _database.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic is null)
                return ExamErrors.TopicNotFound;

            var siblings = await _database.Topics
                .Where(t => t.ChapterId == topic.ChapterId && !t.IsArchived)
                .OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
                .ToListAsync();
            Swap(siblings, topic, direction, (t, order) => t.SortOrder = order);
            await _database.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<Result> SetTopicArchivedAsync(int topicId, bool isArchived)
        {
            var topic = await _database.Topics.FirstOrDefaultAsync(t => t.Id == topicId);
            if (topic is null)
                return ExamErrors.TopicNotFound;

            if (!isArchived && topic.IsArchived && await TopicNameTakenAsync(topic.ChapterId, topic.Name, topicId))
                return ExamErrors.TopicNameTaken;

            topic.IsArchived = isArchived;
            if (!await TrySaveAsync())
                return ExamErrors.TopicNameTaken;
            return Result.Ok();
        }

        // Numbers the list 1, 2, 3... again with the item moved one place up or down.
        // Renumbering also repairs gaps left by archived items.
        public static void Swap<T>(List<T> items, T item, int direction, Action<T, int> setOrder) where T : class
        {
            var index = items.IndexOf(item);
            var target = index + direction;
            if (index >= 0 && target >= 0 && target < items.Count && direction != 0)
            {
                items[index] = items[target];
                items[target] = item;
            }
            for (var i = 0; i < items.Count; i++)
                setOrder(items[i], i + 1);
        }

        private async Task<ChapterDto> GetChapterAsync(int chapterId)
        {
            var chapter = await _database.Chapters.AsNoTracking().FirstAsync(c => c.Id == chapterId);
            var all = await ListAsync((int)chapter.GradeLevel, includeArchived: true);
            return all.Single(c => c.Id == chapterId);
        }

        private Task<bool> ChapterNameTakenAsync(GradeLevel grade, string name, int? exceptId)
        {
            return _database.Chapters.AnyAsync(c => c.GradeLevel == grade && !c.IsArchived && c.Name == name && c.Id != exceptId);
        }

        private Task<bool> TopicNameTakenAsync(int chapterId, string name, int? exceptId)
        {
            return _database.Topics.AnyAsync(t => t.ChapterId == chapterId && !t.IsArchived && t.Name == name && t.Id != exceptId);
        }

        private async Task<bool> TrySaveAsync()
        {
            try
            {
                await _database.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException)
            {
                _database.ChangeTracker.Clear();
                return false;
            }
        }
    }
}
