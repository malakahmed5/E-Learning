namespace ELearning.Shared.DTOs.Admin
{
    // Module 11 (docs/16: O2, O4, O8): growth of the platform, packages that are running out, and one teacher's full page.
    public class GrowthMonthDto
    {
        public DateOnly Month { get; set; }
        public int NewStudents { get; set; }
        public int PaidCodes { get; set; }
    }

    public class PackageAlertDto
    {
        public int TenantId { get; set; }
        public string DisplayName { get; set; } = default!;
        // "Questions", "Gradings" or "Messages".
        public string Kind { get; set; } = default!;
        public string PlanName { get; set; } = default!;
        public int Used { get; set; }
        public int Limit { get; set; }
        public DateTime EndsAt { get; set; }
    }

    public class OwnerGrowthDto
    {
        // The last 12 months, oldest first.
        public List<GrowthMonthDto> Months { get; set; } = [];
        // Packages with 80% or more used.
        public List<PackageAlertDto> Alerts { get; set; } = [];
    }

    public class OwnerPackageDto
    {
        public string PlanName { get; set; } = default!;
        public decimal Price { get; set; }
        public DateTime EndsAt { get; set; }
        // AI only.
        public int QuestionsUsed { get; set; }
        public int QuestionsLimit { get; set; }
        public int GradingsUsed { get; set; }
        public int GradingsLimit { get; set; }
        // WhatsApp only.
        public int MessagesUsed { get; set; }
        public int MessagesLimit { get; set; }
    }

    public class OwnerGroupDto
    {
        public string Name { get; set; } = default!;
        public int GradeLevel { get; set; }
        public int Students { get; set; }
        public int ActiveSubscriptions { get; set; }
    }

    // O4: subscription and device only. No grades, no parent number.
    public class OwnerStudentDto
    {
        public int AccountId { get; set; }
        public string FullName { get; set; } = default!;
        public string PhoneNumber { get; set; } = default!;
        public string GroupName { get; set; } = default!;
        public bool IsActive { get; set; }
        public DateTime? AccessEndsAt { get; set; }
        public bool HasDevice { get; set; }
        // Locked after trying a second device.
        public bool DeviceLocked { get; set; }
    }

    public class OwnerTeacherDto
    {
        public int TenantId { get; set; }
        public string DisplayName { get; set; } = default!;
        public string Slug { get; set; } = default!;
        public bool IsActive { get; set; }
        public DateTime JoinedAt { get; set; }
        public string? TeacherName { get; set; }
        public string? TeacherUsername { get; set; }
        public string? TeacherPhone { get; set; }
        public DateTime? LastLoginAt { get; set; }

        public int Students { get; set; }
        public int ActiveSubscriptions { get; set; }
        public int EndedSubscriptions { get; set; }
        public int NotActivated { get; set; }
        public List<string> Assistants { get; set; } = [];

        // Codes given to this teacher to sell.
        public int CodesGiven { get; set; }
        public int CodesLeft { get; set; }
        public int PaidCodesUsed { get; set; }
        public decimal Income { get; set; }

        public OwnerPackageDto? AiPackage { get; set; }
        public OwnerPackageDto? WhatsAppPackage { get; set; }

        public List<GrowthMonthDto> Months { get; set; } = [];
        // Null when the teacher's database could not be read just now.
        public List<OwnerGroupDto>? Groups { get; set; }
        public List<OwnerStudentDto> StudentList { get; set; } = [];
    }
}
