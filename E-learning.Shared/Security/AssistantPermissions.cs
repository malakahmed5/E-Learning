namespace ELearning.Shared.Security
{
    // What the teacher allows each assistant to do (owner's decision D2.1). The teacher can always do everything.
    // Stored as a number on the assistant's membership; sent to the website as a list of names.
    [Flags]
    public enum AssistantPermission
    {
        None = 0,

        // Add, edit and suspend students, clear their device, approve sign-ups, see the device alerts.
        Students = 1,

        // Add and change groups and centers (every assistant can still see the list of groups).
        Groups = 2,

        // Mark attendance on the board, close a lesson, scan QR cards, add make-up students.
        Attendance = 4,

        // See and mark payments on the board.
        Payments = 8,

        // Extra columns on the board (booklets, notes, ...).
        ExtraColumns = 16,

        // Hand out and email the subscription codes the owner gave this teacher.
        Codes = 32,

        // Module 5 (decision E12): chapters, the question bank, homework and exams, grading and approving results.
        Exams = 64,

        All = Students | Groups | Attendance | Payments | ExtraColumns | Codes | Exams,
    }

    public static class AssistantPermissions
    {
        public static readonly AssistantPermission[] Each =
        [
            AssistantPermission.Students,
            AssistantPermission.Groups,
            AssistantPermission.Attendance,
            AssistantPermission.Payments,
            AssistantPermission.ExtraColumns,
            AssistantPermission.Codes,
            AssistantPermission.Exams,
        ];

        public static List<string> ToNames(AssistantPermission permissions)
        {
            return Each.Where(p => permissions.HasFlag(p)).Select(p => p.ToString()).ToList();
        }

        // Unknown names are ignored, so an old website cannot break the setting.
        public static AssistantPermission FromNames(IEnumerable<string>? names)
        {
            if (names is null)
                return AssistantPermission.All;

            var result = AssistantPermission.None;
            foreach (var name in names)
            {
                if (Enum.TryParse<AssistantPermission>(name, ignoreCase: false, out var permission) && Each.Contains(permission))
                    result |= permission;
            }
            return result;
        }
    }
}
