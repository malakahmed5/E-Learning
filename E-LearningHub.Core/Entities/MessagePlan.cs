namespace ELearningHub.Core.Entities
{
    // Module 8 (docs/15: W3–W5): the WhatsApp packages a teacher buys per month, separate from the AI packages.

    public class MessagePlan : HubEntity
    {
        public string Name { get; set; } = default!;
        // Egyptian pounds per month.
        public decimal Price { get; set; }
        public int MessagesPerMonth { get; set; }
        public bool IsActive { get; set; } = true;
    }

    // One month of a WhatsApp package for one teacher. The amount is copied from the plan.
    public class MessageSubscription : HubEntity
    {
        public int TenantId { get; set; }
        public Tenant Tenant { get; set; } = default!;

        public int? PlanId { get; set; }
        public MessagePlan? Plan { get; set; }
        public string PlanName { get; set; } = default!;
        public decimal Price { get; set; }

        public int MessagesLimit { get; set; }
        // Raised with one guarded update, so two sends at the same moment never pass the limit.
        public int MessagesUsed { get; set; }

        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }

        public AiSubscriptionSource Source { get; set; }
        public int? ActivatedByAccountId { get; set; }
        public Account? ActivatedByAccount { get; set; }
        public string? Note { get; set; }
        public DateTime? EndedEarlyAt { get; set; }
    }
}
