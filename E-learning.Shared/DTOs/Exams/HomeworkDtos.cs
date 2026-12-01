using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Exams
{
    // ---------- Staff: making homework ----------

    public class CreateHomeworkRequest
    {
        [Required, MinLength(2), MaxLength(150)]
        public string Title { get; set; } = default!;

        // The lesson the homework belongs to. It must be a lesson day of every chosen group.
        public DateOnly LessonDate { get; set; }

        [MinLength(1), MaxLength(20)]
        public List<int> GroupIds { get; set; } = [];

        [Range(0, 72)]
        public int CloseHoursBefore { get; set; } = 2;

        [MinLength(1), MaxLength(50)]
        public List<int> QuestionIds { get; set; } = [];

        // The quiz after the homework (E7). 0 questions = no quiz.
        [Range(0, 30)]
        public int QuizQuestionCount { get; set; }

        [Range(0, 100)]
        public int QuizPassPercent { get; set; } = 50;

        [Range(1, 10)]
        public int QuizMaxAttempts { get; set; } = 3;
    }

    public class HomeworkTargetDto
    {
        public int TargetId { get; set; }
        public int GroupId { get; set; }
        public string GroupName { get; set; } = default!;
        public DateOnly LessonDate { get; set; }
        public DateTime OpensAt { get; set; }
        public DateTime ClosesAt { get; set; }
        public int Students { get; set; }
        public int Submitted { get; set; }
        public int Approved { get; set; }
        // Handed in and waiting for a person to grade or approve.
        public int Waiting { get; set; }
    }

    public class HomeworkDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = default!;
        public int GradeLevel { get; set; }
        public int CloseHoursBefore { get; set; }
        public int QuestionCount { get; set; }
        public int MaxScore { get; set; }
        public int QuizQuestionCount { get; set; }
        public int QuizPassPercent { get; set; }
        public int QuizMaxAttempts { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<HomeworkTargetDto> Targets { get; set; } = [];
    }

    public class HomeworkQuestionDto
    {
        public int QuestionId { get; set; }
        public int Points { get; set; }
        public QuestionDto Question { get; set; } = default!;
    }

    public class HomeworkDetailDto : HomeworkDto
    {
        public List<HomeworkQuestionDto> Questions { get; set; } = [];
    }

    public enum StudentHomeworkState
    {
        // Not opened yet (the lesson has not ended).
        Upcoming = 1,
        Open = 2,
        Submitted = 3,
        Approved = 4,
        // Closed without a hand-in: counts as zero (E14).
        Missed = 5,
    }

    public class SubmissionRowDto
    {
        public int StudentId { get; set; }
        public string StudentName { get; set; } = default!;
        public int? SubmissionId { get; set; }
        public StudentHomeworkState State { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public decimal? Score { get; set; }
        public int MaxScore { get; set; }
        // Written or photo answers still without a grade.
        public int Ungraded { get; set; }

        // The quiz after the homework: null when there is none or not tried yet.
        public bool? QuizPassed { get; set; }
        public int QuizAttempts { get; set; }

        // A new deadline the teacher gave this student.
        public DateTime? ExtendedUntil { get; set; }
    }

    public class TargetSubmissionsDto
    {
        public int TargetId { get; set; }
        public int HomeworkId { get; set; }
        public string Title { get; set; } = default!;
        public string GroupName { get; set; } = default!;
        public DateOnly LessonDate { get; set; }
        public DateTime OpensAt { get; set; }
        public DateTime ClosesAt { get; set; }
        public List<SubmissionRowDto> Rows { get; set; } = [];
    }

    // One question with the student's answer, for grading (staff) or for the result (student, after approval).
    public class AnswerReviewDto
    {
        public int QuestionId { get; set; }
        public int? AnswerId { get; set; }
        public QuestionKind Type { get; set; }
        public string Text { get; set; } = default!;
        public int? ImageId { get; set; }
        public int Points { get; set; }
        public List<QuestionChoiceDto> Choices { get; set; } = [];
        public bool? CorrectAnswer { get; set; }
        public string? ModelAnswer { get; set; }

        public int? ChoiceNumber { get; set; }
        public bool? TrueFalse { get; set; }
        public string? AnswerText { get; set; }
        public int? PhotoId { get; set; }
        public decimal? AwardedPoints { get; set; }
        // Multiple choice and true/false are graded by the platform.
        public bool GradedAutomatically { get; set; }

        // Module 6 (A10): the AI's suggested grade and reason. Staff only; never sent to students.
        public decimal? AiPoints { get; set; }
        public string? AiReason { get; set; }
    }

    public class SubmissionReviewDto
    {
        public int SubmissionId { get; set; }
        public int TargetId { get; set; }
        public string Title { get; set; } = default!;
        public string StudentName { get; set; } = default!;
        public StudentHomeworkState State { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public decimal? Score { get; set; }
        public int MaxScore { get; set; }
        public List<AnswerReviewDto> Answers { get; set; } = [];
    }

    public class GradeAnswerRequest
    {
        [Range(0, 100)]
        public decimal Points { get; set; }
    }

    // ---------- Student ----------

    public class MyHomeworkItemDto
    {
        public int TargetId { get; set; }
        public string Title { get; set; } = default!;
        public DateOnly LessonDate { get; set; }
        public DateTime OpensAt { get; set; }
        public DateTime ClosesAt { get; set; }
        public StudentHomeworkState State { get; set; }
        public int QuestionCount { get; set; }
        public int Answered { get; set; }
        // Only after approval.
        public decimal? Score { get; set; }
        public int MaxScore { get; set; }

        public QuizStatusDto? Quiz { get; set; }

        // Set when this homework waits for the quiz of an earlier homework (E7).
        public LockDto? LockedBy { get; set; }
    }

    // The quiz after the homework, as the student sees it.
    public class QuizStatusDto
    {
        public int QuestionCount { get; set; }
        public int PassPercent { get; set; }
        public int MaxAttempts { get; set; }
        public int AttemptsUsed { get; set; }
        public bool Passed { get; set; }
        // The best try so far, as a percentage.
        public int? BestPercent { get; set; }
        // True when the student may start (or continue) a try now.
        public bool CanTry { get; set; }
    }

    public class LockDto
    {
        public int TargetId { get; set; }
        public string Title { get; set; } = default!;
    }

    // ---------- The quiz ----------

    public class QuizQuestionDto
    {
        public int QuestionId { get; set; }
        public QuestionKind Type { get; set; }
        public string Text { get; set; } = default!;
        public int? ImageId { get; set; }
        public List<string> Choices { get; set; } = [];

        // Filled only in the result.
        public int? ChoiceNumber { get; set; }
        public bool? TrueFalse { get; set; }
        public int? CorrectChoiceNumber { get; set; }
        public bool? CorrectAnswer { get; set; }
        public bool? IsCorrect { get; set; }
    }

    public class QuizDto
    {
        public int AttemptId { get; set; }
        public int AttemptNumber { get; set; }
        public int MaxAttempts { get; set; }
        public int PassPercent { get; set; }
        public List<QuizQuestionDto> Questions { get; set; } = [];
    }

    public class QuizAnswerDto
    {
        public int QuestionId { get; set; }

        [Range(1, 6)]
        public int? ChoiceNumber { get; set; }
        public bool? TrueFalse { get; set; }
    }

    public class FinishQuizRequest
    {
        [MaxLength(30)]
        public List<QuizAnswerDto> Answers { get; set; } = [];
    }

    public class QuizResultDto
    {
        public int AttemptNumber { get; set; }
        public int Score { get; set; }
        public int MaxScore { get; set; }
        public bool Passed { get; set; }
        public int AttemptsLeft { get; set; }
        public List<QuizQuestionDto> Questions { get; set; } = [];
    }

    public class ReopenRequest
    {
        // The new deadline, counted from now.
        [Range(1, 168)]
        public int Hours { get; set; } = 24;
    }

    // A question as the student sees it: never the right answer before approval.
    public class MyQuestionDto
    {
        public int QuestionId { get; set; }
        // This student's answer row (to ask the chatbot about it after approval).
        public int? AnswerId { get; set; }
        public QuestionKind Type { get; set; }
        public string Text { get; set; } = default!;
        public int? ImageId { get; set; }
        public int Points { get; set; }
        public List<string> Choices { get; set; } = [];

        public int? ChoiceNumber { get; set; }
        public bool? TrueFalse { get; set; }
        public string? AnswerText { get; set; }
        public int? PhotoId { get; set; }

        // Only after approval.
        public int? CorrectChoiceNumber { get; set; }
        public bool? CorrectAnswer { get; set; }
        public string? ModelAnswer { get; set; }
        public decimal? AwardedPoints { get; set; }
    }

    public class MyHomeworkDto
    {
        public int TargetId { get; set; }
        public string Title { get; set; } = default!;
        public DateTime ClosesAt { get; set; }
        public StudentHomeworkState State { get; set; }
        public bool CanAnswer { get; set; }
        public decimal? Score { get; set; }
        public int MaxScore { get; set; }
        public QuizStatusDto? Quiz { get; set; }
        public LockDto? LockedBy { get; set; }
        public List<MyQuestionDto> Questions { get; set; } = [];
    }

    public class SaveAnswerRequest
    {
        [Range(1, 6)]
        public int? ChoiceNumber { get; set; }
        public bool? TrueFalse { get; set; }

        [MaxLength(4000)]
        public string? Text { get; set; }

        public int? PhotoId { get; set; }
    }
}
