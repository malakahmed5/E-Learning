namespace ELearning.Core.Entities.Exams
{
    // Module 6 (docs/13: A11–A15): the chatbot. Students ask about a chapter (only from the teacher's booklet)
    // or about a mistake in an approved result; the teacher has a helper in the question bank.
    // A15: a student's conversations are seen by that student only — there is no staff screen or endpoint for them.

    public enum ChatKind
    {
        // A student asks about a chapter; answers only from the teacher's booklet.
        Lesson = 1,
        // A student asks why an answer in an approved result was wrong.
        Mistake = 2,
        // The teacher (or an assistant) gets help writing questions and explanations.
        TeacherHelper = 3,
    }

    public class ChatThread : BaseEntity<int>
    {
        // The user (inside this teacher's database) who owns the conversation.
        public int UserId { get; set; }

        public ChatKind Kind { get; set; }
        public string Title { get; set; } = default!;

        public int? ChapterId { get; set; }
        public Chapter? Chapter { get; set; }

        // Mistake: the answer being explained (one of the two).
        public int? HomeworkAnswerId { get; set; }
        public int? ExamAnswerId { get; set; }

        public ICollection<ChatMessage> Messages { get; set; } = [];
    }

    public class ChatMessage : BaseEntity<int>
    {
        public int ThreadId { get; set; }
        public ChatThread Thread { get; set; } = default!;

        // True for what the person wrote, false for the AI's answer.
        public bool FromUser { get; set; }
        public string Text { get; set; } = default!;
    }
}
