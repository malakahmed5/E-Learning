using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Admin
{
    // Module 11 (docs/16: O5-O7): the owner's money. Income = paid codes used; packages and students' cash are not counted.
    public class FinanceDto
    {
        // The first day of the month shown.
        public DateOnly Month { get; set; }
        public int PaidCodes { get; set; }
        public decimal Income { get; set; }
        public decimal Expenses { get; set; }
        public decimal Net { get; set; }
        // The last 12 months, oldest first, ending with the month shown.
        public List<FinanceMonthDto> Months { get; set; } = [];
        public List<FinanceTeacherDto> Teachers { get; set; } = [];
        public List<ExpenseDto> ExpenseList { get; set; } = [];
    }

    public class FinanceMonthDto
    {
        public DateOnly Month { get; set; }
        public decimal Income { get; set; }
        public decimal Expenses { get; set; }
        public decimal Net { get; set; }
    }

    public class FinanceTeacherDto
    {
        public int TenantId { get; set; }
        public string DisplayName { get; set; } = default!;
        // All students, whatever the month.
        public int Students { get; set; }
        // Of the month shown.
        public int NewStudents { get; set; }
        public int PaidCodes { get; set; }
        public decimal Income { get; set; }
    }

    public class ExpenseDto
    {
        public int Id { get; set; }
        public DateOnly Date { get; set; }
        public string Title { get; set; } = default!;
        public decimal Amount { get; set; }
    }

    public class SaveExpenseRequest
    {
        public DateOnly Date { get; set; }

        [Required, MinLength(2), MaxLength(150)]
        public string Title { get; set; } = default!;

        [Range(0.01, 100_000_000)]
        public decimal Amount { get; set; }
    }
}
