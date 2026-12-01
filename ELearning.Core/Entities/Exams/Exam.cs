using ELearning.Core.Entities.Groups;

namespace ELearning.Core.Entities.Exams
{
    // Module 5, phase 3 (docs/12: E8, E10, E11, E17): online exams.

    public enum ExamTiming
    {
        // Everyone at the same time: from StartsAt for DurationMinutes. A late start has less time.
        FixedTime = 1,
        // Open from StartsAt to EndsAt; each student gets DurationMinutes from the moment they start (never past EndsAt).
        Window = 2,
    }

    public class Exam : BaseEntity<int>
    {
        public string Title { get; set; } = default!;
        public GradeLevel GradeLevel { get; set; }

        public ExamTiming Timing { get; set; }
        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }
        public int DurationMinutes { get; set; }
        public int MaxAttempts { get; set; } = 1;

        // E10: a different order of questions and of choices for each student.
        public bool ShuffleQuestions { get; set; } = true;
        public bool ShuffleChoices { get; set; } = true;

        // E2: an exam written as a PDF. The students read the file and fill an answer sheet (Questions marked IsAnswerSheet).
        public int? PaperId { get; set; }
        public ExamPaper? Paper { get; set; }

        // Either a fixed list of questions (ExamQuestion) or rules that draw different questions for each student
        // with the same mix of difficulty (ExamRule). One of the two lists is used.
        public ICollection<ExamQuestion> Questions { get; set; } = [];
        public ICollection<ExamRule> Rules { get; set; } = [];
        public ICollection<ExamGroup> Groups { get; set; } = [];
        public ICollection<ExamAttempt> Attempts { get; set; } = [];
    }

    // The PDF of an exam, kept apart so lists never load the bytes.
    public class ExamPaper : BaseEntity<int>
    {
        public string FileName { get; set; } = default!;
        public byte[] Data { get; set; } = default!;
    }

    public class ExamQuestion : BaseEntity<int>
    {
        public int ExamId { get; set; }
        public Exam Exam { get; set; } = default!;
        public int QuestionId { get; set; }
        public Question Question { get; set; } = default!;
        public int SortOrder { get; set; }
        public int Points { get; set; }
    }

    // "3 easy questions from chapter 2, each worth 2 marks": each student gets their own 3 (E10).
    public class ExamRule : BaseEntity<int>
    {
        public int ExamId { get; set; }
        public Exam Exam { get; set; } = default!;
        public int ChapterId { get; set; }
        public Chapter Chapter { get; set; } = default!;
        public int? TopicId { get; set; }
        public QuestionDifficulty Difficulty { get; set; }
        public int Count { get; set; }
        public int PointsEach { get; set; }
    }

    public class ExamGroup : BaseEntity<int>
    {
        public int ExamId { get; set; }
        public Exam Exam { get; set; } = default!;
        public int GroupId { get; set; }
        public Group Group { get; set; } = default!;
    }

    public class ExamAttempt : BaseEntity<int>
    {
        public int ExamId { get; set; }
        public Exam Exam { get; set; } = default!;
        public int StudentId { get; set; }
        public Students.Student Student { get; set; } = default!;

        public int AttemptNumber { get; set; }
        public DateTime StartedAt { get; set; }
        // When the time runs out for this student. After it the attempt is handed in automatically.
        public DateTime DeadlineAt { get; set; }

        public SubmissionStatus Status { get; set; } = SubmissionStatus.InProgress;
        public DateTime? SubmittedAt { get; set; }
        // True when the time ran out instead of the student pressing "hand in".
        public bool TimedOut { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public int? ApprovedByUserId { get; set; }
        public decimal? Score { get; set; }
        public int MaxScore { get; set; }

        // E10: how many times the student left the exam page (another tab or app).
        public int LeftPageCount { get; set; }

        public ICollection<ExamAttemptQuestion> Questions { get; set; } = [];
        public ICollection<ExamPageEvent> PageEvents { get; set; } = [];
    }

    // One question of one student's attempt, with the order shown to that student and the answer.
    public class ExamAttemptQuestion : BaseEntity<int>
    {
        public int AttemptId { get; set; }
        public ExamAttempt Attempt { get; set; } = default!;
        public int QuestionId { get; set; }
        public Question Question { get; set; } = default!;
        public int SortOrder { get; set; }
        public int Points { get; set; }

        // The order the choices were shown in, as their original numbers ("3,1,4,2"). Empty = the bank's order.
        public string? ChoiceOrder { get; set; }

        // The answer. ChoiceNumber is the choice's number in the bank (not the shown position).
        public int? ChoiceNumber { get; set; }
        public bool? TrueFalse { get; set; }
        public string? Text { get; set; }
        public int? PhotoId { get; set; }
        public AnswerPhoto? Photo { get; set; }

        public decimal? AwardedPoints { get; set; }
        public int? GradedByUserId { get; set; }
        public DateTime? GradedAt { get; set; }

        // Module 6 (A10): the AI's suggested grade and its reason. Only a suggestion: a person grades and approves.
        public decimal? AiPoints { get; set; }
        public string? AiReason { get; set; }
    }

    // E10: when the student left the exam page and came back. The teacher sees the list.
    public class ExamPageEvent : BaseEntity<int>
    {
        public int AttemptId { get; set; }
        public ExamAttempt Attempt { get; set; } = default!;
        public DateTime At { get; set; }
        public bool Left { get; set; }
    }
}
