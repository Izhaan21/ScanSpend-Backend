namespace ExpenseTrackerAPI.DTOs
{
    // DTO for updating a full receipt expense with all ScanSpend fields
    public class UpdateExpenseDto
    {
        // Basic fields
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public DateTime? Date { get; set; }

        // ScanSpend: Merchant info
        public string MerchantName { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string ReceiptNumber { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;

        // ScanSpend: Financial breakdown
        public decimal Total { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Discount { get; set; }

        // ScanSpend: Metadata
        public string Currency { get; set; } = "$";
        public string Memo { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";

        // ScanSpend: Replaced list of items
        public List<CreateExpenseItemDto> Items { get; set; } = new();
    }
}
