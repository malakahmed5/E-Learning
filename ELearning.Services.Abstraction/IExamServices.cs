using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Exams;

namespace ELearning.Services.Abstraction
{
    // Module 5: the teacher's chapters and topics per school year (decision E3: written by the teachers).
    // Teacher and assistants with the "Exams" permission.
    public interface ICurriculumService
    {
        Task<List<ChapterDto>> ListAsync(int gradeLevel, bool includeArchived);
        Task<Result<ChapterDto>> CreateChapterAsync(CreateChapterRequest request);
        Task<Result<ChapterDto>> RenameChapterAsync(int chapterId, RenameRequest request);
        Task<Result> MoveChapterAsync(int chapterId, int direction);
        Task<Result> SetChapterArchivedAsync(int chapterId, bool isArchived);

        Task<Result<ChapterDto>> AddTopicAsync(int chapterId, SaveTopicRequest request);
        Task<Result<ChapterDto>> RenameTopicAsync(int topicId, SaveTopicRequest request);
        Task<Result> MoveTopicAsync(int topicId, int direction);
        Task<Result> SetTopicArchivedAsync(int topicId, bool isArchived);
    }

    // Module 5: the question bank (decisions E1, E2, E4, E5).
    public interface IQuestionBankService
    {
        Task<PaginatedResult<QuestionDto>> ListAsync(QuestionQuery query);
        Task<Result<QuestionDto>> GetAsync(int questionId);
        Task<Result<QuestionDto>> CreateAsync(SaveQuestionRequest request);
        Task<Result<QuestionDto>> UpdateAsync(int questionId, SaveQuestionRequest request);
        Task<Result> SetArchivedAsync(int questionId, bool isArchived);

        Task<Result<UploadedImageDto>> SaveImageAsync(byte[] data);
        Task<Result<QuestionImageFile>> GetImageAsync(int imageId);
    }
}
