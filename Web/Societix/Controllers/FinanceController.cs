using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;
using Societix.Services;

namespace Societix.Controllers;

[Authorize(Roles = "Admin")]
public class FinanceController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public FinanceController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users;
        _db = db;
    }

    private async Task<Society?> GetSocietyAsync()
    {
        var me = (await _users.GetUserAsync(User))!;
        return await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == me.Id);
    }

    // ── DASHBOARD ──────────────────────────────────────────────────────
    public async Task<IActionResult> Index()
    {
        var society = await GetSocietyAsync();
        if (society == null) return Forbid();

        var txList = await _db.BudgetTransactions
            .Where(t => t.SocietyId == society.Id)
            .OrderByDescending(t => t.TransactionDate)
            .ToListAsync();

        // Load into BST for sorted traversal and anomaly detection
        var svc = new FinanceService();
        foreach (var tx in txList) svc.Insert(tx);
        var sorted = svc.InOrder();

        // Run anomaly detection (ML: Z-score)
        FinanceService.DetectAnomalies(sorted);
        await _db.SaveChangesAsync();

        var (labels, income, expense) = FinanceService.MonthlyTotals(sorted);

        var breakdown = sorted
            .GroupBy(t => t.Category)
            .Select(g => new CategorySummary
            {
                Category = g.Key,
                Total = g.Sum(t => t.Type == "Income" ? t.Amount : -t.Amount),
                Count = g.Count()
            })
            .OrderByDescending(c => Math.Abs(c.Total))
            .ToList();

        ViewData["Crumb"] = "Society Finance";
        return View(new BudgetDashboardViewModel
        {
            Society = society,
            TotalIncome = sorted.Where(t => t.Type == "Income").Sum(t => t.Amount),
            TotalExpense = sorted.Where(t => t.Type == "Expense").Sum(t => t.Amount),
            Transactions = sorted.Take(50).ToList(),
            CategoryBreakdown = breakdown,
            Anomalies = sorted.Where(t => t.IsAnomalous).ToList(),
            MonthLabels = labels,
            MonthIncome = income,
            MonthExpense = expense
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddTransaction(
        string type, string title, decimal amount, string category, string? notes, DateTime transactionDate)
    {
        if (string.IsNullOrWhiteSpace(title) || amount <= 0 || amount > 10_000_000)
        {
            TempData["Error"] = "Please enter a valid title and amount (1 – 10,000,000).";
            return RedirectToAction(nameof(Index));
        }

        var society = await GetSocietyAsync();
        if (society == null) return Forbid();

        var uid = _users.GetUserId(User)!;
        _db.BudgetTransactions.Add(new BudgetTransaction
        {
            SocietyId = society.Id,
            Type = type == "Income" ? "Income" : "Expense",
            Title = title.Trim(),
            Amount = amount,
            Category = string.IsNullOrWhiteSpace(category) ? "Other" : category.Trim(),
            Notes = notes?.Trim(),
            TransactionDate = transactionDate == default ? DateTime.UtcNow : transactionDate,
            RecordedByUserId = uid
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Transaction recorded.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTransaction(int id)
    {
        var society = await GetSocietyAsync();
        if (society == null) return Forbid();

        var tx = await _db.BudgetTransactions
            .FirstOrDefaultAsync(t => t.Id == id && t.SocietyId == society.Id);
        if (tx != null) { _db.BudgetTransactions.Remove(tx); await _db.SaveChangesAsync(); TempData["Success"] = "Transaction deleted."; }
        return RedirectToAction(nameof(Index));
    }
}
