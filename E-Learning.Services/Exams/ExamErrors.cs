using ELearning.Shared.CommonResponses;

namespace ELearning.Services.Exams
{
    // Errors of Module 5. The code (first text) is stable: the website translates it.
    public static class ExamErrors
    {
        public static Error ChapterNotFound => Error.NotFound("Exams.ChapterNotFound", "This chapter was not found.");
        public static Error ChapterNameTaken => Error.Conflict("Exams.ChapterNameTaken", "Another chapter of this year already has this name.");
        public static Error ChapterArchived => Error.Conflict("Exams.ChapterArchived", "This chapter is archived. Restore it first.");
        public static Error TopicNotFound => Error.NotFound("Exams.TopicNotFound", "This topic was not found.");
        public static Error TopicNameTaken => Error.Conflict("Exams.TopicNameTaken", "This chapter already has a topic with this name.");
        public static Error TopicArchived => Error.Conflict("Exams.TopicArchived", "This topic is archived. Restore it first.");
        public static Error TopicOtherChapter => Error.Validation("Exams.TopicOtherChapter", "This topic belongs to another chapter.");

        public static Error QuestionNotFound => Error.NotFound("Exams.QuestionNotFound", "This question was not found.");
        public static Error ChoicesNeeded => Error.Validation("Exams.ChoicesNeeded", "A multiple choice question needs 2 to 6 choices, with exactly one right answer.");
        public static Error ChoiceEmpty => Error.Validation("Exams.ChoiceEmpty", "Every choice needs a text.");
        public static Error ChoicesRepeated => Error.Validation("Exams.ChoicesRepeated", "Two choices have the same text.");
        public static Error TrueFalseAnswerNeeded => Error.Validation("Exams.TrueFalseAnswerNeeded", "Choose whether the statement is true or false.");

        public static Error ImportFileType => Error.Validation("Exams.ImportFileType", "Upload a Word (.docx), Excel (.xlsx), CSV or text file.");
        public static Error ImportFileTooLarge => Error.Validation("Exams.ImportFileTooLarge", "The file must be smaller than 5 MB.");
        public static Error ImportEmpty => Error.Validation("Exams.ImportEmpty", "No questions were found in this file. Check that it follows the template.");
        public static Error ImportRow(int number) => Error.Validation("Exams.ImportRow", $"Question {number} of the list has a problem. Preview the file again.");
        public static Error ImageNotFound => Error.NotFound("Exams.ImageNotFound", "This picture was not found.");
        public static Error ImageTooLarge => Error.Validation("Exams.ImageTooLarge", "The picture must be smaller than 1 MB.");
        public static Error ImageType => Error.Validation("Exams.ImageType", "Only PNG, JPEG or WebP pictures are accepted.");

        // ---------- Homework ----------
        public static Error HomeworkNotFound => Error.NotFound("Homework.NotFound", "This homework was not found.");
        public static Error GroupNotFound => Error.NotFound("Homework.GroupNotFound", "One of the groups was not found.");
        public static Error GroupsOfOneYear => Error.Validation("Homework.GroupsOfOneYear", "All the groups must be of the same school year.");
        public static Error NotALessonDay(string groupName) => Error.Validation("Homework.NotALessonDay", $"The group {groupName} has no lesson on this date.");
        public static Error LessonHasHomework(string groupName) => Error.Conflict("Homework.LessonHasHomework", $"The group {groupName} already has homework for this lesson.");
        public static Error QuestionsNotUsable => Error.Validation("Homework.QuestionsNotUsable", "Some questions were not found, are archived, or are for another school year.");
        public static Error HasSubmissions => Error.Conflict("Homework.HasSubmissions", "Students already started this homework, so it cannot be deleted.");
        public static Error SubmissionNotFound => Error.NotFound("Homework.SubmissionNotFound", "This hand-in was not found.");
        public static Error AnswerNotFound => Error.NotFound("Homework.AnswerNotFound", "This answer was not found.");
        public static Error NotSubmittedYet => Error.Conflict("Homework.NotSubmittedYet", "The student has not handed this in yet.");
        public static Error AutoGraded => Error.Conflict("Homework.AutoGraded", "Multiple choice and true/false answers are graded by the platform.");
        public static Error PointsTooHigh(int max) => Error.Validation("Homework.PointsTooHigh", $"The grade cannot be more than {max}.");
        public static Error StillUngraded => Error.Conflict("Homework.StillUngraded", "Grade every written and photo answer before approving.");
        public static Error AlreadyApproved => Error.Conflict("Homework.AlreadyApproved", "This hand-in was already approved.");

        // ---------- Student side ----------
        public static Error NotForYou => Error.NotFound("Homework.NotFound", "This homework was not found.");
        public static Error NotOpenYet => Error.Conflict("Homework.NotOpenYet", "This homework opens after the lesson.");
        public static Error Closed => Error.Conflict("Homework.Closed", "This homework is closed.");
        public static Error AlreadySubmitted => Error.Conflict("Homework.AlreadySubmitted", "You already handed this in.");
        public static Error QuestionNotInHomework => Error.Validation("Homework.QuestionNotInHomework", "This question is not part of the homework.");
        public static Error AnswerDoesNotFit => Error.Validation("Homework.AnswerDoesNotFit", "This kind of answer does not fit this question.");
        public static Error PhotoTooLarge => Error.Validation("Homework.PhotoTooLarge", "The photo must be smaller than 4 MB.");
        public static Error SubscriptionNeeded => Error.Forbidden("Subscription.Required", "Your subscription has ended. Enter a code to continue.");
        public static Error NotAStudent => Error.Forbidden("Homework.NotAStudent", "Only students solve homework.");

        // ---------- Quiz and reopening ----------
        public static Error QuizNotEnoughQuestions(int available) => Error.Validation("Homework.QuizNotEnoughQuestions", $"The chapters of this homework have only {available} multiple choice or true/false questions left for the quiz.");
        public static Error NoQuiz => Error.NotFound("Homework.NoQuiz", "This homework has no quiz.");
        public static Error QuizAfterHandIn => Error.Conflict("Homework.QuizAfterHandIn", "The quiz opens after you hand in the homework.");
        public static Error QuizNoTriesLeft => Error.Conflict("Homework.QuizNoTriesLeft", "You used all the tries of this quiz. Ask your teacher.");
        public static Error QuizAlreadyPassed => Error.Conflict("Homework.QuizAlreadyPassed", "You already passed this quiz.");
        public static Error QuizAttemptNotFound => Error.NotFound("Homework.QuizAttemptNotFound", "This quiz try was not found.");
        public static Error QuizAttemptFinished => Error.Conflict("Homework.QuizAttemptFinished", "This quiz try is already finished.");
        public static Error LockedByQuiz(string title) => Error.Conflict("Homework.LockedByQuiz", $"Pass the quiz of \"{title}\" first.");
        public static Error AlreadyHandedIn => Error.Conflict("Homework.AlreadyHandedIn", "The student already handed this in.");
        public static Error StudentNotInGroup => Error.NotFound("Homework.StudentNotInGroup", "This student is not in this group.");

        // ---------- Exams ----------
        public static Error ExamNotFound => Error.NotFound("Exam.NotFound", "This exam was not found.");
        public static Error ExamQuestionsOrRules => Error.Validation("Exam.QuestionsOrRules", "Choose questions, rules that pick questions for each student, or a PDF with its answer sheet (only one of them).");
        public static Error ExamWindow => Error.Validation("Exam.Window", "The exam must end after it starts, and last at least as long as its duration.");
        public static Error ExamRuleNotEnough(string chapter, int available) => Error.Validation("Exam.RuleNotEnough", $"The chapter {chapter} has only {available} questions for one of the rules.");
        public static Error ExamHasAttempts => Error.Conflict("Exam.HasAttempts", "Students already started this exam, so it cannot be deleted.");
        public static Error AttemptNotFound => Error.NotFound("Exam.AttemptNotFound", "This exam attempt was not found.");
        public static Error ExamNotStarted => Error.Conflict("Exam.NotStarted", "The exam has not started yet.");
        public static Error ExamEnded => Error.Conflict("Exam.Ended", "The exam has ended.");
        public static Error ExamNoAttemptsLeft => Error.Conflict("Exam.NoAttemptsLeft", "You used all the attempts of this exam.");
        public static Error ExamTimeOver => Error.Conflict("Exam.TimeOver", "The time of this attempt is over.");
        public static Error PaperNotFound => Error.NotFound("Exam.PaperNotFound", "This PDF was not found. Upload it again.");
        public static Error PaperTooLarge => Error.Validation("Exam.PaperTooLarge", "The PDF must be smaller than 20 MB.");
        public static Error PaperType => Error.Validation("Exam.PaperType", "Only PDF files are accepted.");
        public static Error AnswerSheetNeeded => Error.Validation("Exam.AnswerSheetNeeded", "A PDF exam needs its answer sheet: at least one question.");
        public static Error AnswerSheetItem(int number) => Error.Validation("Exam.AnswerSheetItem", $"Question {number} of the answer sheet needs its right answer.");
        public static Error ExamNotForYou => Error.NotFound("Exam.NotFound", "This exam was not found.");
    }
}
