using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ExpenseTrackerAPI.Data;
using ExpenseTrackerAPI.DTOs;
using ExpenseTrackerAPI.Models;

namespace ExpenseTrackerAPI.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ExpensesController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ExpensesController(AppDbContext context)
        {
            _context = context;
        }

        // ─────────────────────────────────────────────
        // HELPER: Extracts the logged-in user's ID from their JWT token
        // ─────────────────────────────────────────────
        private int GetUserId()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.Parse(userIdClaim!);
        }

        // ─────────────────────────────────────────────
        // GET /api/expenses/summary
        // Returns total spent and category-wise breakdown
        // ─────────────────────────────────────────────
        [HttpGet("summary")]
        public async Task<IActionResult> GetExpensesSummary()
        {
            int userId = GetUserId();

            var userExpenses = await _context.Expenses
                .Where(e => e.UserId == userId)
                .ToListAsync();

            var totalSpent = userExpenses.Sum(e => e.Total);
            var totalCount = userExpenses.Count;

            var categoryBreakdown = userExpenses
                .GroupBy(e => e.Category)
                .Select(g => new
                {
                    Category = g.Key,
                    TotalAmount = g.Sum(e => e.Total),
                    Count = g.Count()
                })
                .OrderByDescending(c => c.TotalAmount)
                .ToList();

            return Ok(new
            {
                TotalSpent = totalSpent,
                TotalCount = totalCount,
                CategoryBreakdown = categoryBreakdown
            });
        }

        // ─────────────────────────────────────────────
        // GET /api/expenses
        // Returns ALL expenses for the logged-in user (with their items)
        // ─────────────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> GetAllExpenses()
        {
            int userId = GetUserId();

            var expenses = await _context.Expenses
                .Where(e => e.UserId == userId)
                .Include(e => e.Items)             // Load items alongside each expense
                .OrderByDescending(e => e.Date)
                .Select(e => new
                {
                    e.Id,
                    e.Title,
                    e.MerchantName,
                    e.Category,
                    e.Date,
                    e.Total,
                    e.Subtotal,
                    e.Tax,
                    e.Discount,
                    e.Currency,
                    e.PaymentMethod,
                    e.Address,
                    e.Phone,
                    e.ReceiptNumber,
                    e.Memo,
                    e.Status,
                    Items = e.Items.Select(i => new
                    {
                        i.Id,
                        i.Name,
                        i.Price,
                        i.Quantity
                    }).ToList()
                })
                .ToListAsync();

            return Ok(expenses);
        }

        // ─────────────────────────────────────────────
        // GET /api/expenses/{id}
        // Returns a single expense by ID (with its items)
        // ─────────────────────────────────────────────
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetExpenseById(int id)
        {
            int userId = GetUserId();

            var expense = await _context.Expenses
                .Where(e => e.Id == id && e.UserId == userId)
                .Include(e => e.Items)
                .Select(e => new
                {
                    e.Id,
                    e.Title,
                    e.MerchantName,
                    e.Category,
                    e.Date,
                    e.Total,
                    e.Subtotal,
                    e.Tax,
                    e.Discount,
                    e.Currency,
                    e.PaymentMethod,
                    e.Address,
                    e.Phone,
                    e.ReceiptNumber,
                    e.Memo,
                    e.Status,
                    Items = e.Items.Select(i => new
                    {
                        i.Id,
                        i.Name,
                        i.Price,
                        i.Quantity
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            if (expense == null)
                return NotFound(new { Error = "Expense not found." });

            return Ok(expense);
        }

        // ─────────────────────────────────────────────
        // POST /api/expenses
        // Creates a new expense with optional nested items
        // ─────────────────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> CreateExpense([FromBody] CreateExpenseDto dto)
        {
            int userId = GetUserId();

            var expense = new Expense
            {
                Title        = dto.MerchantName.Length > 0 ? dto.MerchantName : dto.Title,
                MerchantName = dto.MerchantName,
                Category     = dto.Category,
                Date         = dto.Date ?? DateTime.UtcNow,
                Total        = dto.Total,
                Subtotal     = dto.Subtotal,
                Tax          = dto.Tax,
                Discount     = dto.Discount,
                Currency     = dto.Currency,
                PaymentMethod = dto.PaymentMethod,
                Address      = dto.Address,
                Phone        = dto.Phone,
                ReceiptNumber = dto.ReceiptNumber,
                Memo         = dto.Memo,
                Status       = dto.Status,
                UserId       = userId,
                // Map incoming DTO items to ExpenseItem entities
                Items = dto.Items.Select(i => new ExpenseItem
                {
                    Name     = i.Name,
                    Price    = i.Price,
                    Quantity = i.Quantity
                }).ToList()
            };

            _context.Expenses.Add(expense);
            await _context.SaveChangesAsync();   // EF Core saves expense + all items in one transaction

            return CreatedAtAction(nameof(GetExpenseById), new { id = expense.Id }, new
            {
                expense.Id,
                expense.MerchantName,
                expense.Category,
                expense.Total,
                expense.Date,
                ItemCount = expense.Items.Count
            });
        }

        // ─────────────────────────────────────────────
        // PUT /api/expenses/{id}
        // Updates an existing expense and replaces its items
        // ─────────────────────────────────────────────
        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateExpense(int id, [FromBody] UpdateExpenseDto dto)
        {
            int userId = GetUserId();

            var expense = await _context.Expenses
                .Include(e => e.Items)   // Load existing items so we can replace them
                .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

            if (expense == null)
                return NotFound(new { Error = "Expense not found." });

            // Update all fields
            expense.Title         = dto.MerchantName.Length > 0 ? dto.MerchantName : dto.Title;
            expense.MerchantName  = dto.MerchantName;
            expense.Category      = dto.Category;
            expense.Total         = dto.Total;
            expense.Subtotal      = dto.Subtotal;
            expense.Tax           = dto.Tax;
            expense.Discount      = dto.Discount;
            expense.Currency      = dto.Currency;
            expense.PaymentMethod = dto.PaymentMethod;
            expense.Address       = dto.Address;
            expense.Phone         = dto.Phone;
            expense.ReceiptNumber = dto.ReceiptNumber;
            expense.Memo          = dto.Memo;
            expense.Status        = dto.Status;

            if (dto.Date.HasValue)
                expense.Date = dto.Date.Value;

            // Replace all child items with the new list from the request
            expense.Items.Clear();
            expense.Items.AddRange(dto.Items.Select(i => new ExpenseItem
            {
                Name     = i.Name,
                Price    = i.Price,
                Quantity = i.Quantity
            }));

            await _context.SaveChangesAsync();

            return Ok(new
            {
                Message = "Expense updated successfully.",
                expense.Id,
                expense.MerchantName,
                expense.Total,
                expense.Date,
                ItemCount = expense.Items.Count
            });
        }

        // ─────────────────────────────────────────────
        // DELETE /api/expenses/{id}
        // Deletes an expense AND all its items (via cascade)
        // ─────────────────────────────────────────────
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteExpense(int id)
        {
            int userId = GetUserId();

            var expense = await _context.Expenses
                .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

            if (expense == null)
                return NotFound(new { Error = "Expense not found." });

            _context.Expenses.Remove(expense);
            await _context.SaveChangesAsync();   // Cascade deletes all child items automatically

            return Ok(new { Message = $"Expense '{expense.MerchantName}' deleted successfully." });
        }
    }
}
