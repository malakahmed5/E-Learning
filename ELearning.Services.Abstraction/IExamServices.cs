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

        // E2: questions from a Word or Excel file. First a preview with the problems of each question,
        // then the questions the teacher kept are saved together.
        Task<Result<ImportPreviewDto>> PreviewImportAsync(int chapterId, Difficulty difficulty, int points, string fileName, byte[] data);
        Task<Result<ImportResultDto>> ImportAsync(ImportQuestionsRequest request);
        byte[] ImportTemplate(bool word);
    }

    // Module 5, phase 2: homework (staff side). Teacher and assistants with the "Exams" permission.
    public interface IHomeworkService
    {
        Task<Result<HomeworkDetailDto>> CreateAsync(CreateHomeworkRequest request);
        Task<List<HomeworkDto>> ListAsync(int? groupId);
        Task<Result<HomeworkDetailDto>> GetAsync(int homeworkId);
        Task<Result> DeleteAsync(int homeworkId);

        Task<Result<TargetSubmissionsDto>> GetSubmissionsAsync(int targetId);
        Task<Result<SubmissionReviewDto>> GetSubmissionAsync(int submissionId);
        Task<Result<SubmissionReviewDto>> GradeAnswerAsync(int answerId, decimal points);
        Task<Result<SubmissionReviewDto>> ApproveAsync(int submissionId);
        Task<Result<QuestionImageFile>> GetPhotoAsync(int photoId);

        // E14: a new deadline for one student who missed it, and a fresh start of the quiz tries.
        Task<Result<TargetSubmissionsDto>> ReopenAsync(int targetId, int studentId, int hours);
        Task<Result<TargetSubmissionsDto>> ResetQuizAsync(int submissionId);
    }

    // Module 5, phase 2: homework (student side). Only the student's own group and own answers.
    public interface IMyHomeworkService
    {
        Task<Result<List<MyHomeworkItemDto>>> ListAsync();
        Task<Result<MyHomeworkDto>> GetAsync(int targetId);
        Task<Result<MyHomeworkDto>> SaveAnswerAsync(int targetId, int questionId, SaveAnswerRequest request);
        Task<Result<MyHomeworkDto>> SubmitAsync(int targetId);
        Task<Result<UploadedImageDto>> SavePhotoAsync(byte[] data);
        Task<Result<QuestionImageFile>> GetPhotoAsync(int photoId);
        Task<Result<QuestionImageFile>> GetQuestionImageAsync(int targetId, int imageId);

        // The quiz after the homework (E7).
        Task<Result<QuizDto>> StartQuizAsync(int targetId);
        Task<Result<QuizResultDto>> FinishQuizAsync(int targetId, int attemptId, FinishQuizRequest request);
    }

    // Module 5, phase 3: online exams, staff side. Teacher and assistants with the "Exams" permission.
    public interface IExamService
    {
        Task<Result<ExamDto>> CreateAsync(CreateExamRequest request);
        Task<List<ExamDto>> ListAsync(int? groupId);
        Task<Result> DeleteAsync(int examId);
        Task<Result<ExamResultsDto>> GetResultsAsync(int examId);
        Task<Result<AttemptReviewDto>> GetAttemptAsync(int attemptId);
        Task<Result<AttemptReviewDto>> GradeAnswerAsync(int answerId, decimal points);
        Task<Result<AttemptReviewDto>> ApproveAsync(int attemptId);
        Task<Result<List<HonourEntryDto>>> HonourBoardAsync(int examId);

        // E2: an exam written as a PDF.
        Task<Result<UploadedImageDto>> SavePaperAsync(string fileName, byte[] data);
        Task<Result<ExamPaperFile>> GetPaperAsync(int examId);
    }

    // Module 6 (docs/13): AI packages. The owner sets packages and turns them on for teachers;
    // the teacher and assistants see this month's package and what is left.
    public interface IAiQuotaService
    {
        Task<List<ELearning.Shared.DTOs.Ai.AiPlanDto>> ListPlansAsync();
        Task<Result<ELearning.Shared.DTOs.Ai.AiPlanDto>> CreatePlanAsync(ELearning.Shared.DTOs.Ai.SaveAiPlanRequest request);
        Task<Result<ELearning.Shared.DTOs.Ai.AiPlanDto>> UpdatePlanAsync(int planId, ELearning.Shared.DTOs.Ai.SaveAiPlanRequest request);
        Task<List<ELearning.Shared.DTOs.Ai.AiTeacherDto>> ListTeachersAsync();
        Task<Result<ELearning.Shared.DTOs.Ai.AiTeacherDto>> ActivateAsync(int tenantId, ELearning.Shared.DTOs.Ai.ActivateAiPlanRequest request);
        Task<Result> StopAsync(int tenantId);
        Task<ELearning.Shared.DTOs.Ai.AiStatusDto> GetStatusAsync();
    }

    // Module 6 (docs/13: A9, A10): the teacher's material, AI question writing, AI grade suggestions.
    public interface IAiTeachingService
    {
        Task<Result<ELearning.Shared.DTOs.Ai.ChapterMaterialDto>> SaveMaterialAsync(int chapterId, string fileName, byte[] data);
        Task<Result<ELearning.Shared.DTOs.Ai.ChapterMaterialDto>> GetMaterialInfoAsync(int chapterId);
        Task<Result<ExamPaperFile>> GetMaterialFileAsync(int chapterId);
        Task<Result> DeleteMaterialAsync(int chapterId);
        Task<Result<ImportPreviewDto>> GenerateAsync(ELearning.Shared.DTOs.Ai.GenerateQuestionsRequest request);
        Task<Result<ELearning.Shared.DTOs.Ai.AiSuggestionDto>> SuggestHomeworkAsync(int answerId);
        Task<Result<ELearning.Shared.DTOs.Ai.AiSuggestionDto>> SuggestExamAsync(int answerId);
    }

    // Module 6 (docs/13: A11–A15): the chatbot. Each person sees only their own conversations.
    public interface IChatService
    {
        Task<Result<ELearning.Shared.DTOs.Ai.ChatHomeDto>> HomeAsync();
        Task<Result<ELearning.Shared.DTOs.Ai.ChatThreadDto>> GetAsync(int threadId);
        Task<Result<ELearning.Shared.DTOs.Ai.ChatThreadDto>> StartAsync(ELearning.Shared.DTOs.Ai.StartChatRequest request);
        Task<Result<ELearning.Shared.DTOs.Ai.ChatThreadDto>> SendAsync(int threadId, ELearning.Shared.DTOs.Ai.SendChatRequest request);
        Task<ELearning.Shared.DTOs.Ai.ChatSettingsDto> GetSettingsAsync();
        Task<Result<ELearning.Shared.DTOs.Ai.ChatSettingsDto>> SetSettingsAsync(ELearning.Shared.DTOs.Ai.ChatSettingsDto request);
    }

    // Module 7 (docs/14): points and leaderboards.
    public interface IPointsService
    {
        Task<ELearning.Shared.DTOs.Points.PointsSettingsDto> GetSettingsAsync();
        Task<ELearning.Shared.DTOs.Points.PointsSettingsDto> SetSettingsAsync(ELearning.Shared.DTOs.Points.PointsSettingsDto request);
        Task<Result<ELearning.Shared.DTOs.Points.LeaderboardDto>> LeaderboardAsync(int gradeLevel, bool term);
        Task<Result<ELearning.Shared.DTOs.Points.LeaderboardDto>> MyLeaderboardAsync(bool term);
    }

    // Module 7 (docs/14: P8, P9): the teacher's analytics. Teacher only.
    public interface IAnalyticsService
    {
        Task<ELearning.Shared.DTOs.Points.AnalyticsDto> GetAsync(DateOnly? month);
    }

    // Module 8 (docs/15): WhatsApp packages (owner) and the teacher's WhatsApp page.
    public interface IMessagePackageService
    {
        Task<List<ELearning.Shared.DTOs.Messaging.MessagePlanDto>> ListPlansAsync();
        Task<Result<ELearning.Shared.DTOs.Messaging.MessagePlanDto>> SavePlanAsync(int? planId, ELearning.Shared.DTOs.Messaging.SaveMessagePlanRequest request);
        Task<List<ELearning.Shared.DTOs.Messaging.MessageTeacherDto>> ListTeachersAsync();
        Task<Result<ELearning.Shared.DTOs.Messaging.MessageTeacherDto>> ActivateAsync(int tenantId, ELearning.Shared.DTOs.Messaging.ActivateMessagePlanRequest request);
        Task<Result> StopAsync(int tenantId);
        Task<ELearning.Shared.DTOs.Messaging.MessagePeriodDto?> CurrentForAsync(int tenantId);
    }

    public interface IWhatsAppService
    {
        Task<ELearning.Shared.DTOs.Messaging.WhatsAppStatusDto> StatusAsync();
        Task<ELearning.Shared.DTOs.Messaging.WhatsAppSettingsDto> SaveSettingsAsync(ELearning.Shared.DTOs.Messaging.WhatsAppSettingsDto request);
        Task<PaginatedResult<ELearning.Shared.DTOs.Messaging.ParentMessageDto>> MessagesAsync(string? kind, string? status, int pageIndex);
    }

    // Module 5, phase 3: online exams, student side.
    public interface IMyExamService
    {
        Task<Result<List<MyExamItemDto>>> ListAsync();
        Task<Result<ExamSessionDto>> StartAsync(int examId);
        Task<Result<ExamSessionDto>> GetAttemptAsync(int attemptId);
        Task<Result<ExamSessionDto>> SaveAnswerAsync(int attemptId, int questionId, SaveAnswerRequest request);
        Task<Result<ExamSessionDto>> SubmitAsync(int attemptId);
        Task<Result> RecordPageEventAsync(int attemptId, bool left);
        Task<Result<QuestionImageFile>> GetQuestionImageAsync(int attemptId, int imageId);
        Task<Result<List<HonourEntryDto>>> HonourBoardAsync(int examId);
        Task<Result<ExamPaperFile>> GetPaperAsync(int attemptId);
    }
}
