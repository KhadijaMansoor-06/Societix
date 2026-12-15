using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;
using Societix.Services;

namespace Societix.Controllers;

/// <summary>
/// MODULE B — Student Academic Planner (Student only)
/// DSA  : Min-Heap (Priority Queue) for task urgency ordering
///        AVL Tree for O(log n) category-based lookup
/// IDS  : Poisson distribution — event attendance probability model
/// </summary>
[Authorize(Roles = "Student")]
public class PlannerController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public PlannerController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users; _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var me = (await _users.GetUserAsync(User))!;

        var dbTasks = await _db.PlannerTasks
            .Where(t => t.StudentId == me.Id)
            .OrderBy(t => t.Priority).ThenBy(t => t.DueDate)
            .ToListAsync();

        // ── Min-Heap: insert all tasks, drain for priority-sorted list
        var heap = new TaskMinHeap();
        var avl  = new CategoryAvlTree();

        foreach (var t in dbTasks)
        {
            var pt = new PlannerTask(t.Id, t.Title, t.Category, t.DueDate, t.Priority, t.IsDone, t.Note);
            heap.Insert(pt);
            if (!t.IsDone) avl.Add(pt);
        }

        var sorted     = heap.DrainSorted();
        var categories = avl.AllCategories();
        var today      = DateTime.UtcNow;

        // ── Poisson: λ = avg monthly event attendances over last 3 months
        var attendances = await _db.EventAttendances
            .Where(a => a.StudentId == me.Id && a.CheckedInAt.HasValue)
            .ToListAsync();

        double lambda = 0;
        if (attendances.Any())
        {
            var start = new DateTime(today.Year, today.Month, 1).AddMonths(-2);
            var monthlyCounts = new int[3];
            for (int i = 0; i < 3; i++)
            {
                var m = start.AddMonths(i);
                monthlyCounts[i] = attendances.Count(a =>
                    a.CheckedInAt!.Value.Year == m.Year && a.CheckedInAt!.Value.Month == m.Month);
            }
            lambda = monthlyCounts.Average();
        }

        int targetK = 2; // "Will I attend at least 2 events next month?"
        var narrative = PoissonModel.Narrative(lambda, targetK);

        ViewData["Crumb"] = "Academic Planner";
        return View(new PlannerViewModel
        {
            AllTasks         = dbTasks,
            Sorted           = sorted,
            Categories       = categories,
            Total            = dbTasks.Count,
            Done             = dbTasks.Count(t => t.IsDone),
            Overdue          = dbTasks.Count(t => !t.IsDone && t.DueDate < today),
            PoissonLambda    = Math.Round(lambda, 2),
            PoissonNarrative = narrative
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddTask(string title, string category, int priority, DateTime dueDate, string? note)
    {
        if (string.IsNullOrWhiteSpace(title)) { TempData["Error"] = "Title required."; return RedirectToAction(nameof(Index)); }
        var me = (await _users.GetUserAsync(User))!;
        _db.PlannerTasks.Add(new StudentPlannerTask
        {
            StudentId = me.Id,
            Title     = title.Trim(),
            Category  = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim(),
            Priority  = Math.Clamp(priority, 1, 5),
            DueDate   = dueDate == default ? DateTime.UtcNow.AddDays(7) : dueDate,
            Note      = note?.Trim()
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Task added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleDone(int id)
    {
        var me = (await _users.GetUserAsync(User))!;
        var task = await _db.PlannerTasks.FirstOrDefaultAsync(t => t.Id == id && t.StudentId == me.Id);
        if (task != null) { task.IsDone = !task.IsDone; await _db.SaveChangesAsync(); }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTask(int id)
    {
        var me = (await _users.GetUserAsync(User))!;
        var task = await _db.PlannerTasks.FirstOrDefaultAsync(t => t.Id == id && t.StudentId == me.Id);
        if (task != null) { _db.PlannerTasks.Remove(task); await _db.SaveChangesAsync(); TempData["Success"] = "Task deleted."; }
        return RedirectToAction(nameof(Index));
    }

    // ── Filter by category (uses AVL search on backend) ─────────────
    [HttpGet]
    public async Task<IActionResult> ByCategory(string category)
    {
        var me      = (await _users.GetUserAsync(User))!;
        var dbTasks = await _db.PlannerTasks.Where(t => t.StudentId == me.Id).ToListAsync();

        var avl = new CategoryAvlTree();
        foreach (var t in dbTasks)
            avl.Add(new PlannerTask(t.Id, t.Title, t.Category, t.DueDate, t.Priority, t.IsDone, t.Note));

        // O(log n) AVL lookup
        var filtered = avl.Get(category);
        return Json(filtered.Select(t => new { t.Id, t.Title, t.Priority, due = t.DueDate.ToString("dd MMM yyyy"), t.IsDone }));
    }
}
