using System.ComponentModel.DataAnnotations;

namespace ExpenseTrackerAPI.DTOs
{
    // DTO for creating a single receipt line item
    public class CreateExpenseItemDto
    {
        [Required]
        public string Name { get; set; } = string.Empty;         // e.g. "BigMac"

        [Range(0, double.MaxValue)]
        public decimal Price { get; set; }                       // e.g. 6.00

        [Range(1, int.MaxValue)]
        public int Quantity { get; set; } = 1;                   // e.g. 2
    }

    // DTO for creating a full receipt expense with all ScanSpend fields
    public class CreateExpenseDto
    {
        // Basic fields
        public string Title { get; set; } = string.Empty;         // Fallback title
        public string Category { get; set; } = string.Empty;
        public DateTime? Date { get; set; }

        // ScanSpend: Merchant info
        public string MerchantName { get; set; } = string.Empty;  // e.g. "McDonald's"
        public string Address { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string ReceiptNumber { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;

        // ScanSpend: Financial breakdown
        [Range(0, double.MaxValue)]
        public decimal Total { get; set; }                        // Final amount paid

        [Range(0, double.MaxValue)]
        public decimal Subtotal { get; set; }

        [Range(0, double.MaxValue)]
        public decimal Tax { get; set; }

        [Range(0, double.MaxValue)]
        public decimal Discount { get; set; }

        // ScanSpend: Metadata
        public string Currency { get; set; } = "$";
        public string Memo { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";

        // ScanSpend: List of line items on the receipt
        public List<CreateExpenseItemDto> Items { get; set; } = new();
    }
}
