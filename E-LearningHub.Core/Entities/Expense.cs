namespace ELearningHub.Core.Entities
{
    // Module 11 (docs/16: O5): money the platform owner spent (server, OpenAI, advertising...), typed in by the owner.
    public class Expense : HubEntity
    {
        public DateOnly Date { get; set; }
        public string Title { get; set; } = default!;
        // Egyptian pounds.
        public decimal Amount { get; set; }
        public int CreatedByAccountId { get; set; }
    }
}
