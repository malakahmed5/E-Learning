using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Exams
{
    // ---------- Chapters and topics ----------

    public class ChapterDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public int GradeLevel { get; set; }
        public int SortOrder { get; set; }
        public bool IsArchived { get; set; }

        // Questions in use (not archived) in this chapter.
        public int QuestionCount { get; set; }
        public List<TopicDto> Topics { get; set; } = [];
    }

    public class TopicDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public int SortOrder { get; set; }
        public bool IsArchived { get; set; }
        public int QuestionCount { get; set; }
    }

    public class CreateChapterRequest
    {
        [Required, MinLength(2), MaxLength(150)]
        public string Name { get; set; } = default!;

        [Range(1, 6)]
        public int GradeLevel { get; set; }
    }

    public class RenameRequest
    {
        [Required, MinLength(2), MaxLength(150)]
        public string Name { get; set; } = default!;
    }

    public class SaveTopicRequest
    {
        [Required, MinLength(2), MaxLength(150)]
        public string Name { get; set; } = default!;
    }

    public class MoveRequest
    {
        // -1 = one place up, 1 = one place down.
        [Range(-1, 1)]
        public int Direction { get; set; }
    }

    public class SetArchivedRequest
    {
        public bool IsArchived { get; set; }
    }

    // ---------- Questions ----------

    public enum QuestionKind
    {
        MultipleChoice = 1,
        TrueFalse = 2,
        Written = 3,
        Photo = 4,
    }

    public enum Difficulty
    {
        Easy = 1,
        Medium = 2,
        Hard = 3,
    }

    public class QuestionChoiceDto
    {
        public string Text { get; set; } = default!;
        public bool IsCorrect { get; set; }
    }

    public class QuestionDto
    {
        public int Id { get; set; }
        public int GradeLevel { get; set; }
        public int ChapterId { get; set; }
        public string ChapterName { get; set; } = default!;
        public int? TopicId { get; set; }
        public string? TopicName { get; set; }
        public QuestionKind Type { get; set; }
        public Difficulty Difficulty { get; set; }
        public string Text { get; set; } = default!;
        public int? ImageId { get; set; }
        public bool? CorrectAnswer { get; set; }
        public string? ModelAnswer { get; set; }
        public int Points { get; set; }
        public bool IsArchived { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<QuestionChoiceDto> Choices { get; set; } = [];
    }

    public class SaveQuestionRequest
    {
        [Range(1, int.MaxValue)]
        public int ChapterId { get; set; }

        public int? TopicId { get; set; }

        [EnumDataType(typeof(QuestionKind))]
        public QuestionKind Type { get; set; }

        [EnumDataType(typeof(Difficulty))]
        public Difficulty Difficulty { get; set; }

        [Required, MinLength(2), MaxLength(4000)]
        public string Text { get; set; } = default!;

        public int? ImageId { get; set; }

        public bool? CorrectAnswer { get; set; }

        [MaxLength(4000)]
        public string? ModelAnswer { get; set; }

        [Range(1, 100)]
        public int Points { get; set; } = 1;

        [MaxLength(6)]
        public List<QuestionChoiceDto> Choices { get; set; } = [];
    }

    public class QuestionQuery
    {
        [Range(1, 6)]
        public int? GradeLevel { get; set; }
        public int? ChapterId { get; set; }
        public int? TopicId { get; set; }
        public QuestionKind? Type { get; set; }
        public Difficulty? Difficulty { get; set; }

        [MaxLength(100)]
        public string? Search { get; set; }

        public bool IncludeArchived { get; set; }

        [Range(1, int.MaxValue)]
        public int PageIndex { get; set; } = 1;

        [Range(1, 100)]
        public int PageSize { get; set; } = 20;
    }

    public class UploadedImageDto
    {
        public int Id { get; set; }
    }

    public class QuestionImageFile
    {
        public string ContentType { get; set; } = default!;
        public byte[] Data { get; set; } = default!;
    }
}
