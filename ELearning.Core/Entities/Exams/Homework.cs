using ELearning.Core.Entities.Groups;

namespace ELearning.Core.Entities.Exams
{
    // Module 5, phase 2 (docs/12: E6, E9, E11–E14): homework tied to a lesson.

    // One homework: its questions (from the bank) and the rules. It is given to one or more groups (HomeworkTarget).
    public class Homework : BaseEntity<int>
    {
        public string Title { get; set; } = default!;
        public GradeLevel GradeLevel { get; set; }

        // How many hours before the group's next lesson the homework closes (E6).
        public int CloseHoursBefore { get; set; }

        // The quiz after the homework (E7, phase 2b). 0 questions = no quiz.
        public int QuizQuestionCount { get; set; }
        public int QuizPassPercent { get; set; } = 50;
        public int QuizMaxAttempts { get; set; } = 3;

        public ICollection<HomeworkQuestion> Questions { get; set; } = [];
        public ICollection<HomeworkTarget> Targets { get; set; } = [];
    }

    public class HomeworkQuestion : BaseEntity<int>
    {
        public int HomeworkId { get; set; }
        public Homework Homework { get; set; } = default!;

        public int QuestionId { get; set; }
        public Question Question { get; set; } = default!;

        public int SortOrder { get; set; }

        // Copied from the question when the homework is made, so changing the bank later does not change old marks.
        public int Points { get; set; }
    }

    // The homework for one group's lesson. Times come from the group's schedule (HomeworkSchedule).
    public class HomeworkTarget : BaseEntity<int>
    {
        public int HomeworkId { get; set; }
        public Homework Homework { get; set; } = default!;

        public int GroupId { get; set; }
        public Group Group { get; set; } = default!;

        public DateOnly LessonDate { get; set; }
        public DateTime OpensAt { get; set; }
        public DateTime ClosesAt { get; set; }

        public ICollection<HomeworkSubmission> Submissions { get; set; } = [];
    }

    public enum SubmissionStatus
    {
        // The student opened it and may have saved some answers.
        InProgress = 1,
        // Handed in. Multiple choice and true/false are graded; written and photo answers wait for a person.
        Submitted = 2,
        // A person checked it: the student now sees the grade and the right answers (E11).
        Approved = 3,
    }

    public class HomeworkSubmission : BaseEntity<int>
    {
        public int TargetId { get; set; }
        public HomeworkTarget Target { get; set; } = default!;

        public int StudentId { get; set; }
        public Students.Student Student { get; set; } = default!;

        public SubmissionStatus Status { get; set; } = SubmissionStatus.InProgress;
        public DateTime? SubmittedAt { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public int? ApprovedByUserId { get; set; }

        // Filled when every answer has a grade.
        public decimal? Score { get; set; }
        public int MaxScore { get; set; }

        public ICollection<HomeworkAnswer> Answers { get; set; } = [];
        public ICollection<QuizAttempt> QuizAttempts { get; set; } = [];
    }

    public class HomeworkAnswer : BaseEntity<int>
    {
        public int SubmissionId { get; set; }
        public HomeworkSubmission Submission { get; set; } = default!;

        public int QuestionId { get; set; }
        public Question Question { get; set; } = default!;

        // Multiple choice: the position (1, 2, 3...) of the chosen choice.
        public int? ChoiceNumber { get; set; }
        // True/false.
        public bool? TrueFalse { get; set; }
        // Written answer.
        public string? Text { get; set; }
        // Photo of a handwritten solution.
        public int? PhotoId { get; set; }
        public AnswerPhoto? Photo { get; set; }

        // Null until graded: automatically for multiple choice and true/false, by a person for the rest.
        public decimal? AwardedPoints { get; set; }
        public int? GradedByUserId { get; set; }
        public DateTime? GradedAt { get; set; }

        // Module 6 (A10): the AI's suggested grade and its reason. Only a suggestion: a person grades and approves.
        public decimal? AiPoints { get; set; }
        public string? AiReason { get; set; }
    }

    // A new deadline for one student (E14): the teacher reopens homework the student missed (for example, with an excuse).
    public class HomeworkExtension : BaseEntity<int>
    {
        public int TargetId { get; set; }
        public HomeworkTarget Target { get; set; } = default!;

        public int StudentId { get; set; }
        public Students.Student Student { get; set; } = default!;

        public DateTime ClosesAt { get; set; }
        public int? GrantedByUserId { get; set; }
    }

    // One try at the quiz after the homework (E7). Questions are drawn at random from the bank
    // (multiple choice and true/false of the homework's chapters), different on each try.
    public class QuizAttempt : BaseEntity<int>
    {
        public int SubmissionId { get; set; }
        public HomeworkSubmission Submission { get; set; } = default!;

        public int AttemptNumber { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? FinishedAt { get; set; }
        public int Score { get; set; }
        public int MaxScore { get; set; }
        public bool Passed { get; set; }

        public ICollection<QuizAttemptQuestion> Questions { get; set; } = [];
    }

    public class QuizAttemptQuestion : BaseEntity<int>
    {
        public int AttemptId { get; set; }
        public QuizAttempt Attempt { get; set; } = default!;

        public int QuestionId { get; set; }
        public Question Question { get; set; } = default!;

        public int SortOrder { get; set; }
        public int? ChoiceNumber { get; set; }
        public bool? TrueFalse { get; set; }
        public bool IsCorrect { get; set; }
    }

    // Photos students upload with their answers. Kept apart so lists never load the bytes.
    public class AnswerPhoto : BaseEntity<int>
    {
        public int StudentId { get; set; }
        public string ContentType { get; set; } = default!;
        public byte[] Data { get; set; } = default!;
    }
}
