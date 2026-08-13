using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTrackerAPI.Models
{
    // Represents one individual line item on a scanned receipt
    // e.g., "BigMac x1 = $6.00" or "Fries x2 = $4.00"
    public class ExpenseItem
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        [Precision(18, 2)]
        public decimal Price { get; set; }

        public int Quantity { get; set; } = 1;

        // Foreign Key — links this item to its parent Expense
        public int ExpenseId { get; set; }
        public Expense Expense { get; set; } = null!;
    }
}
