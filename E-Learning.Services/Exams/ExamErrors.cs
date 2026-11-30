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

        public static Error ImageNotFound => Error.NotFound("Exams.ImageNotFound", "This picture was not found.");
        public static Error ImageTooLarge => Error.Validation("Exams.ImageTooLarge", "The picture must be smaller than 1 MB.");
        public static Error ImageType => Error.Validation("Exams.ImageType", "Only PNG, JPEG or WebP pictures are accepted.");
    }
}
