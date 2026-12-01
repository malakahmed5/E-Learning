namespace ELearningHub.Core.Entities
{
    // Module 6 (docs/13: A2–A8): the AI packages a teacher buys per month.

    // A package the owner offers ("الباقة الصغيرة: 300 سؤال + 1000 تصحيح بـ 200 جنيه"). Set in the owner's dashboard.
    public class AiPlan : HubEntity
    {
        public string Name { get; set; } = default!;

        // Egyptian pounds per month.
        public decimal Price { get; set; }

        // How many questions the AI may write, and how many answers it may grade, in one month.
        public int QuestionsPerMonth { get; set; }
        public int GradingsPerMonth { get; set; }

        // Hidden plans stay on the teachers who have them, but cannot be chosen again.
        public bool IsActive { get; set; } = true;
    }

    public enum AiSubscriptionSource
    {
        // Turned on by the owner (a trial or a gift) until Paymob is built (A5).
        Owner = 1,
        // Bought online (Module 10).
        Paymob = 2,
    }

    // One month of a package for one teacher. What is not used ends with the month (A3, A7).
    // The amounts are copied from the plan, so changing a plan later does not change a month already given.
    public class AiSubscription : HubEntity
    {
        public int TenantId { get; set; }
        public Tenant Tenant { get; set; } = default!;

        public int? PlanId { get; set; }
        public AiPlan? Plan { get; set; }
        public string PlanName { get; set; } = default!;
        public decimal Price { get; set; }

        public int QuestionsLimit { get; set; }
        public int GradingsLimit { get; set; }

        // Counted up with one guarded update, so two uses at the same moment never pass the limit.
        public int QuestionsUsed { get; set; }
        public int GradingsUsed { get; set; }

        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }

        public AiSubscriptionSource Source { get; set; }
        public int? ActivatedByAccountId { get; set; }
        public Account? ActivatedByAccount { get; set; }
        public string? Note { get; set; }

        // Set when the owner stops it, or a new month replaces it before its end.
        public DateTime? EndedEarlyAt { get; set; }
    }

    public enum AiUsageKind
    {
        GenerateQuestions = 1,
        GradeWritten = 2,
        GradePhoto = 3,
        // A chatbot answer: counted from the gradings (docs/13: A12).
        Chat = 4,
    }

    // Every use, with who did it (A8): the teacher sees who used how much.
    public class AiUsage : HubEntity
    {
        public int SubscriptionId { get; set; }
        public AiSubscription Subscription { get; set; } = default!;
        public int TenantId { get; set; }
        public int AccountId { get; set; }
        public Account Account { get; set; } = default!;

        public AiUsageKind Kind { get; set; }
        // Questions written, or answers graded.
        public int Units { get; set; }

        // True when the AI call failed and the units were given back.
        public bool Refunded { get; set; }
    }
}
