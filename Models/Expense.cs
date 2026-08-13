using Microsoft.EntityFrameworkCore;

namespace ExpenseTrackerAPI.Models
{
    public class Expense
    {
        public int Id { get; set; }

        // ─── Basic fields (kept from v1 for backward compatibility) ───
        public string Title { get; set; } = string.Empty;      // Kept for simple usage
        public string Category { get; set; } = string.Empty;
        public DateTime Date { get; set; } = DateTime.UtcNow;

        // ─── ScanSpend: Receipt merchant info ───
        public string MerchantName { get; set; } = string.Empty;  // e.g. "McDonald's"
        public string Address { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string ReceiptNumber { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;  // e.g. "Cash", "Card"

        // ─── ScanSpend: Financial breakdown ───
        [Precision(18, 2)]
        public decimal Total { get; set; }                  // Final amount paid

        [Precision(18, 2)]
        public decimal Subtotal { get; set; }               // Before tax/discount

        [Precision(18, 2)]
        public decimal Tax { get; set; }

        [Precision(18, 2)]
        public decimal Discount { get; set; }

        // ─── ScanSpend: Extra metadata ───
        public string Currency { get; set; } = "$";
        public string Memo { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";     // e.g. "Pending", "Approved"

        // ─── Relationship: One Expense has many Items ───
        // EF Core will handle saving/loading these automatically
        public List<ExpenseItem> Items { get; set; } = new();

        // ─── Foreign Key: links this expense to a user ───
        public int UserId { get; set; }
        public User User { get; set; } = null!;
    }
}
