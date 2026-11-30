using ELearning.Shared.CommonResponses;

namespace ELearning.Services.Tracking
{
    // Every error of the tracking board. The code (first text) is stable: the website translates it.
    public static class TrackingErrors
    {
        public static Error NotALessonDay => Error.Validation("Board.NotALessonDay", "The student's group has no lesson on this date.");
        public static Error FutureLesson => Error.Validation("Board.FutureLesson", "Attendance cannot be set for a lesson that has not happened yet.");
        public static Error FilterNotAllowed => Error.Forbidden("Auth.PermissionDenied", "The teacher has not allowed you to do this.");
        public static Error ColumnRequired => Error.Validation("Board.ColumnRequired", "Choose the column to filter by.");

        public static Error WrongPaymentMode => Error.Conflict("Board.WrongPaymentMode", "This teacher's students pay in another way (per lesson or per month).");
        public static Error MakeUpRecord => Error.Conflict("Board.MakeUpRecord", "This day is a make-up. Remove the make-up to change it.");
        public static Error MakeUpSameGroup => Error.Validation("Board.MakeUpSameGroup", "A make-up is a lesson of another group.");
        public static Error MakeUpNotFound => Error.NotFound("Board.MakeUpNotFound", "This make-up was not found.");
        public static Error AlreadyMarkedThatDay => Error.Conflict("Board.AlreadyMarkedThatDay", "The student already has a mark on that day.");
        public static Error CardNotFound => Error.NotFound("Board.CardNotFound", "This card does not belong to any student.");
        public static Error CardSuspended => Error.Conflict("Board.CardSuspended", "This student is suspended.");
        public static Error CardOtherGroup(string name, string groupName) => Error.Conflict("Board.CardOtherGroup", $"{name} is in the group {groupName}.");

        public static Error ColumnNotFound => Error.NotFound("Board.ColumnNotFound", "This column was not found.");
        public static Error ColumnArchived => Error.Conflict("Board.ColumnArchived", "This column is archived. Restore it first.");
        public static Error ColumnNameTaken => Error.Conflict("Board.ColumnNameTaken", "Another column already has this name.");
        public static Error ColumnGradeMismatch => Error.Validation("Board.ColumnGradeMismatch", "This column is for another grade.");
    }
}
