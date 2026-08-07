using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ExpenseTrackerAPI.Data;
using ExpenseTrackerAPI.DTOs;
using ExpenseTrackerAPI.Models;

namespace ExpenseTrackerAPI.Controllers
{
    // [Authorize] means: ALL endpoints in this controller require a valid JWT token.
    // If you call without a token, you get 401 Unauthorized.
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ExpensesController : ControllerBase
    {
        private readonly AppDbContext _context;

        // Constructor: .NET injects the database context automatically
        public ExpensesController(AppDbContext context)
        {
            _context = context;
        }

        // ─────────────────────────────────────────────
        // HELPER: Extracts the logged-in user's ID from their JWT token
        // ─────────────────────────────────────────────
        private int GetUserId()
        {
            // The JWT token contains a "nameidentifier" claim with the user's ID
            // We stored this when we created the token in AuthController
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.Parse(userIdClaim!);
        }

        // ─────────────────────────────────────────────
        // GET /api/expenses
        // Returns ALL expenses for the currently logged-in user
        // ─────────────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> GetAllExpenses()
        {
            int userId = GetUserId();

            // Fetch only expenses that belong to the logged-in user
            var expenses = await _context.Expenses
                .Where(e => e.UserId == userId)
                .OrderByDescending(e => e.Date)  // Newest expenses first
                .Select(e => new
                {
                    e.Id,
                    e.Title,
                    e.Amount,
                    e.Category,
                    e.Date
                })
                .ToListAsync();

            return Ok(expenses);
        }

        // ─────────────────────────────────────────────
        // GET /api/expenses/summary
        // Returns total spent and category-wise breakdown of expenses
        // ─────────────────────────────────────────────
        [HttpGet("summary")]
        public async Task<IActionResult> GetExpensesSummary()
        {
            int userId = GetUserId();

            // 1. Get all expenses for this user
            var userExpenses = await _context.Expenses
                .Where(e => e.UserId == userId)
                .ToListAsync();

            // 2. Calculate summary statistics
            var totalSpent = userExpenses.Sum(e => e.Amount);
            var totalCount = userExpenses.Count;

            // 3. Group by category and sum amount
            var categoryBreakdown = userExpenses
                .GroupBy(e => e.Category)
                .Select(g => new
                {
                    Category = g.Key,
                    TotalAmount = g.Sum(e => e.Amount),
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
        // GET /api/expenses/{id}
        // Returns a single expense by its ID
        // Note: we use "{id:int}" route constraint to avoid conflict with "summary"
        // ─────────────────────────────────────────────
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetExpenseById(int id)
        {
            int userId = GetUserId();

            var expense = await _context.Expenses
                .Where(e => e.Id == id && e.UserId == userId)
                .Select(e => new
                {
                    e.Id,
                    e.Title,
                    e.Amount,
                    e.Category,
                    e.Date
                })
                .FirstOrDefaultAsync();

            // If expense not found OR belongs to a different user: return 404
            if (expense == null)
                return NotFound(new { Error = "Expense not found." });

            return Ok(expense);
        }

        // ─────────────────────────────────────────────
        // POST /api/expenses
        // Creates a new expense for the logged-in user
        // ─────────────────────────────────────────────
        [HttpPost]
        public async Task<IActionResult> CreateExpense([FromBody] CreateExpenseDto dto)
        {
            int userId = GetUserId();

            // Build the Expense object using the validated DTO data
            var expense = new Expense
            {
                Title    = dto.Title,
                Amount   = dto.Amount,
                Category = dto.Category,
                Date     = DateTime.UtcNow,
                UserId   = userId   // Link this expense to the logged-in user
            };

            _context.Expenses.Add(expense);         // Stage the new expense
            await _context.SaveChangesAsync();       // Commit to the database

            // Return 201 Created with the new expense data
            return CreatedAtAction(nameof(GetExpenseById), new { id = expense.Id }, new
            {
                expense.Id,
                expense.Title,
                expense.Amount,
                expense.Category,
                expense.Date
            });
        }

        // ─────────────────────────────────────────────
        // PUT /api/expenses/{id}
        // Updates an existing expense
        // ─────────────────────────────────────────────
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateExpense(int id, [FromBody] UpdateExpenseDto dto)
        {
            int userId = GetUserId();

            // Find the expense that belongs to this user
            var expense = await _context.Expenses
                .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

            if (expense == null)
                return NotFound(new { Error = "Expense not found." });

            // Update the fields with the new values from the request
            expense.Title    = dto.Title;
            expense.Amount   = dto.Amount;
            expense.Category = dto.Category;

            // If user provides a new date, update it. Otherwise, keep the original date.
            if (dto.Date.HasValue)
                expense.Date = dto.Date.Value;

            await _context.SaveChangesAsync();   // Save changes to MySQL

            return Ok(new
            {
                Message = "Expense updated successfully.",
                expense.Id,
                expense.Title,
                expense.Amount,
                expense.Category,
                expense.Date
            });
        }

        // ─────────────────────────────────────────────
        // DELETE /api/expenses/{id}
        // Deletes an expense by its ID
        // ─────────────────────────────────────────────
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteExpense(int id)
        {
            int userId = GetUserId();

            var expense = await _context.Expenses
                .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

            if (expense == null)
                return NotFound(new { Error = "Expense not found." });

            _context.Expenses.Remove(expense);   // Stage the deletion
            await _context.SaveChangesAsync();   // Commit to the database

            return Ok(new { Message = $"Expense '{expense.Title}' deleted successfully." });
        }
    }
}
