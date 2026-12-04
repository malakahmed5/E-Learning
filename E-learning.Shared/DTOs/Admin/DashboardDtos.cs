using ELearning.Shared.DTOs.Codes;

namespace ELearning.Shared.DTOs.Admin
{
    // The owner's dashboard (decision L10 of 2026-11-26). Everything the owner sees about the platform.

    public class DashboardOverviewDto
    {
        public int Teachers { get; set; }
        public int ActiveTeachers { get; set; }
        public int Assistants { get; set; }

        // Each person counts once, even when they study with several teachers.
        public int Students { get; set; }
        public int NewStudentsThisWeek { get; set; }

        // Counted per teacher (a student with two teachers has two subscriptions).
        public int ActiveSubscriptions { get; set; }
        public int EndedSubscriptions { get; set; }
        public int NotActivated { get; set; }

        public int CodesAvailable { get; set; }
        public int FreeWeekCodesUsed { get; set; }
        public int PaidCodesUsed { get; set; }

        // Paid (30-day) codes used x the platform fee. Free-week codes bring no money.
        public decimal ExpectedIncome { get; set; }
        public decimal MonthlyFee { get; set; }

        // New students in each of the last 8 weeks, oldest first. Weeks start on Saturday.
        public List<WeekCountDto> NewStudentsByWeek { get; set; } = [];

        // Teachers whose database could not be read just now (their subscription numbers are missing).
        public List<string> UnreachableTeachers { get; set; } = [];
    }

    public class WeekCountDto
    {
        public DateOnly WeekStart { get; set; }
        public int Count { get; set; }
    }

    public class DashboardTeacherDto
    {
        public int TenantId { get; set; }
        public string DisplayName { get; set; } = default!;
        public string Slug { get; set; } = default!;
        public bool IsActive { get; set; }
        public string? TeacherName { get; set; }
        public string? TeacherUsername { get; set; }
        public DateTime? TeacherLastLoginAt { get; set; }

        public int Assistants { get; set; }
        public int Students { get; set; }
        public int ActiveSubscriptions { get; set; }

        // Null when the teacher's database could not be read just now.
        public int? Groups { get; set; }

        public int FreeWeekCodesUsed { get; set; }
        public int PaidCodesUsed { get; set; }
        public decimal ExpectedIncome { get; set; }
    }

    public class DashboardSecurityDto
    {
        // Students locked because they tried a second device (until a device is cleared).
        public List<LockedAccountDto> DeviceLocks { get; set; } = [];

        // Accounts locked for a while after too many wrong passwords or codes.
        public List<LockedAccountDto> PasswordLocks { get; set; } = [];

        // The latest owner actions and code actions, newest first.
        public List<PlatformAuditLogDto> RecentActions { get; set; } = [];
    }

    public class LockedAccountDto
    {
        public int AccountId { get; set; }
        public string FullName { get; set; } = default!;
        public string PhoneNumber { get; set; } = default!;
        public DateTime LockedAt { get; set; }

        // For password locks: when the lock ends by itself.
        public DateTime? LockedUntil { get; set; }

        // The teachers this person belongs to.
        public List<string> Teachers { get; set; } = [];
    }
}
