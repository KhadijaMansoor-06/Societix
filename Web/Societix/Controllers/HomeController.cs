using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;

namespace Societix.Controllers;

public class HomeController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public HomeController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users;
        _db = db;
    }

    internal static string TimeAgo(DateTime utc)
    {
        var d = DateTime.UtcNow - utc;
        if (d.TotalMinutes < 1) return "Just now";
        if (d.TotalHours < 1) return $"{(int)d.TotalMinutes} min ago";
        if (d.TotalDays < 1) return $"{(int)d.TotalHours} hours ago";
        if (d.TotalDays < 2) return "Yesterday";
        return $"{(int)d.TotalDays} days ago";
    }

    // ---------- STUDENT DASHBOARD ----------
    [Authorize(Roles = "Student")]
    public async Task<IActionResult> Index()
    {
        var me = await _users.GetUserAsync(User);
        var name = string.IsNullOrWhiteSpace(me?.FullName) ? "Student" : me!.FullName;
        ViewBag.StudentName = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? name;

        var students = await _users.GetUsersInRoleAsync("Student");
        var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var newThisMonth = students.Count(s => s.CreatedAt >= monthStart);

        var mine = await _db.MembershipApplications.Include(a => a.Society)
            .Where(a => a.StudentId == me!.Id).OrderByDescending(a => a.AppliedAt).ToListAsync();

       // participation chart: distinct students who applied in each of the last 6 months
// Uses AppliedAt timestamps spread across seeded history for a realistic curve
var now = DateTime.UtcNow;
var start = new DateTime(now.Year, now.Month, 1).AddMonths(-5);
var rows = await _db.MembershipApplications
    .Where(a => a.AppliedAt >= start)
    .Select(a => new { a.AppliedAt, a.StudentId })
    .ToListAsync();

var labels = new List<string>();
var values = new List<int>();
for (int i = 0; i < 6; i++)
{
    var m = start.AddMonths(i);
    labels.Add(m.ToString("MMM yyyy"));
    values.Add(rows
        .Where(r => r.AppliedAt.Year == m.Year && r.AppliedAt.Month == m.Month)
        .Select(r => r.StudentId)
        .Distinct()
        .Count());
}

        var vm = new StudentDashboardViewModel
        {
            TotalStudents = students.Count,
            StudentsGrowth = students.Count == 0 ? 0 : Math.Round(newThisMonth * 100.0 / students.Count, 1),
            TotalSocieties = await _db.Societies.CountAsync(),
            MyApplications = mine.Count,
            Pending = mine.Count(a => a.Status == "Pending"),
            Accepted = mine.Count(a => a.Status == "Accepted"),
            Rejected = mine.Count(a => a.Status == "Rejected"),
            UpcomingEvents = await _db.Events.CountAsync(e => e.EventDate >= DateTime.Today),
            Events = await _db.Events.Where(e => e.EventDate >= DateTime.Today).OrderBy(e => e.EventDate).Take(20).ToListAsync(),
            Announcements = await _db.Announcements.OrderByDescending(a => a.CreatedAt).Take(15).ToListAsync(),
            MonthLabels = labels.ToArray(),
            MonthValues = values.ToArray(),
            Activity = mine.Take(10).Select(a => new ActivityItem
            {
                Icon = a.Status == "Accepted" ? "bi-check2-circle" : a.Status == "Rejected" ? "bi-x-circle" : "bi-file-earmark-plus",
                Text = a.Status == "Pending" ? $"Applied to {a.Society?.Name}" : $"Application to {a.Society?.Name} {a.Status.ToLower()}",
                Time = TimeAgo(a.ReviewedAt ?? a.AppliedAt),
                Tone = a.Status == "Accepted" ? "teal" : a.Status == "Rejected" ? "purple" : "blue"
            }).ToList()
        };
        return View(vm);
    }

    // ---------- HELP & SETTINGS (dono roles) ----------
    [Authorize]
    public IActionResult Help() => View();

    [Authorize]
    public IActionResult Settings() =>
        User.IsInRole("Admin") ? RedirectToAction("Society", "Admin") : RedirectToAction("Profile", "Students");

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}