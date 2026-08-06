using Microsoft.EntityFrameworkCore;

namespace ExpenseTrackerAPI.Models
{
    public class Expense
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        [Precision(18, 2)]
        public decimal Amount { get; set; }
        public string Category { get; set; } = string.Empty;
        public DateTime Date { get; set; } = DateTime.UtcNow;

        // Foreign Key - links this expense to a specific user
        public int UserId { get; set; }
        public User User { get; set; } = null!;
    }
}
