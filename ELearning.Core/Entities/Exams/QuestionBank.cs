using ELearning.Core.Entities.Groups;

namespace ELearning.Core.Entities.Exams
{
    // Module 5, decisions E1–E5 (docs/12): the teacher's own chapters and topics per school year,
    // and a question bank that homework, quizzes and exams are built from.

    // A chapter of one school year ("الفصل الأول: الكهربية"). Teachers write their own (no ready ministry curriculum).
    public class Chapter : BaseEntity<int>
    {
        public string Name { get; set; } = default!;
        public GradeLevel GradeLevel { get; set; }

        // Position in the list (1, 2, 3...). The teacher can move chapters up and down.
        public int SortOrder { get; set; }

        // Archived, never deleted: old questions and exams keep their chapter.
        public bool IsArchived { get; set; }

        public ICollection<Topic> Topics { get; set; } = [];
    }

    // A topic inside a chapter ("قانون أوم"). Questions can be filed under a topic, so the AI (Module 6)
    // and random exams can pick from one topic.
    public class Topic : BaseEntity<int>
    {
        public int ChapterId { get; set; }
        public Chapter Chapter { get; set; } = default!;

        public string Name { get; set; } = default!;
        public int SortOrder { get; set; }
        public bool IsArchived { get; set; }
    }

    public enum QuestionType
    {
        MultipleChoice = 1,
        TrueFalse = 2,
        // The student types the answer. A person grades it (the AI will suggest a grade in Module 6).
        Written = 3,
        // The student uploads a photo of a handwritten solution. A person grades it.
        Photo = 4,
    }

    public enum QuestionDifficulty
    {
        Easy = 1,
        Medium = 2,
        Hard = 3,
    }

    public class Question : BaseEntity<int>
    {
        public GradeLevel GradeLevel { get; set; }

        // Empty only for the answer sheet of a PDF exam (IsAnswerSheet): those are not bank questions.
        public int? ChapterId { get; set; }
        public Chapter? Chapter { get; set; }

        // Optional: a question can belong to the whole chapter.
        public int? TopicId { get; set; }
        public Topic? Topic { get; set; }

        public QuestionType Type { get; set; }
        public QuestionDifficulty Difficulty { get; set; }

        // The question text. Equations are written in LaTeX between \( and \) (the equation editor does this).
        public string Text { get; set; } = default!;

        // Optional picture (a drawing, a circuit, a graph).
        public int? ImageId { get; set; }
        public QuestionImage? Image { get; set; }

        // True/false questions only: the right answer.
        public bool? CorrectAnswer { get; set; }

        // Written and photo questions: the model answer the grader compares with (never shown to students before approval).
        public string? ModelAnswer { get; set; }

        // How many marks the question is worth.
        public int Points { get; set; } = 1;

        public bool IsArchived { get; set; }

        // E2: one box of a PDF exam's answer sheet ("question 3: choose أ–د"). Never shown in the bank, never reused.
        public bool IsAnswerSheet { get; set; }

        // Multiple choice only: 2 to 6 choices, exactly one right.
        public ICollection<QuestionChoice> Choices { get; set; } = [];
    }

    public class QuestionChoice : BaseEntity<int>
    {
        public int QuestionId { get; set; }
        public Question Question { get; set; } = default!;

        public string Text { get; set; } = default!;
        public bool IsCorrect { get; set; }
        public int SortOrder { get; set; }
    }

    // Pictures of questions, kept apart from the questions so lists never load the bytes.
    public class QuestionImage : BaseEntity<int>
    {
        public string ContentType { get; set; } = default!;
        public byte[] Data { get; set; } = default!;
    }
}
