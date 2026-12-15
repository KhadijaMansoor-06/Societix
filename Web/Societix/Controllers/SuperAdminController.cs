using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;
using Societix.Services;

namespace Societix.Controllers;

/// <summary>
/// Super Admin portal — platform-level administration.
/// Only users with the "SuperAdmin" role can access these actions.
/// </summary>
[Authorize(Roles = "SuperAdmin")]
public class SuperAdminController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public SuperAdminController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users;
        _db = db;
    }

    // ── DASHBOARD ──────────────────────────────────────────────────────
    public async Task<IActionResult> Index()
    {
        ViewData["Crumb"] = "Super Admin Dashboard";

        var students = await _users.GetUsersInRoleAsync("Student");
        var admins = await _users.GetUsersInRoleAsync("Admin");
        var societies = await _db.Societies.AsNoTracking().ToListAsync();

        var since = DateTime.UtcNow.AddDays(-7);
        var anomalyCount = await _db.LoginAudits
            .CountAsync(l => l.AnomalyFlag != null && l.AttemptedAt >= since);

        var pendingRequests = await _db.AdminApprovalRequests
            .Include(r => r.User)
            .Where(r => r.Status == "Pending")
            .OrderBy(r => r.CreatedAt)
            .Take(10)
            .ToListAsync();

        var recentLogs = await _db.LoginAudits
            .Include(l => l.User)
            .OrderByDescending(l => l.AttemptedAt)
            .Take(20)
            .ToListAsync();

        // Build society graph, run BFS to find clusters
        var clusters = BuildClusters(societies);

        var vm = new SuperAdminDashboardViewModel
        {
            TotalStudents = students.Count,
            TotalAdmins = admins.Count,
            TotalSocieties = societies.Count,
            PendingApprovals = pendingRequests.Count(r => r.Status == "Pending"),
            TotalApplications = await _db.MembershipApplications.CountAsync(),
            AnomaliesThisWeek = anomalyCount,
            PendingRequests = pendingRequests,
            RecentAuditLogs = recentLogs,
            AllSocieties = societies,
            SocietyClusters = clusters.Take(8).Select(c => new SocietyClusterItem
            {
                ClusterId = c.ClusterId,
                SocietyNames = c.SocietyNames.Take(6).ToList(),
                SharedDomains = c.SharedDomains.Take(4).ToList()
            }).ToList()
        };

        return View(vm);
    }

    // ── ADMIN APPROVAL ─────────────────────────────────────────────────
    public async Task<IActionResult> Approvals()
    {
        ViewData["Crumb"] = "Admin Registration Approvals";
        var requests = await _db.AdminApprovalRequests
            .Include(r => r.User)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
        return View(requests);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveAdmin(int id)
    {
        var req = await _db.AdminApprovalRequests.Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == id && r.Status == "Pending");
        if (req?.User == null) { TempData["Error"] = "Request not found."; return RedirectToAction(nameof(Approvals)); }

        req.Status = "Approved";
        req.ReviewedAt = DateTime.UtcNow;
        req.ReviewedByUserId = _users.GetUserId(User);

        // Activate the admin account (unlock it)
        await _users.SetLockoutEndDateAsync(req.User, null);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Admin account for '{req.SocietyName}' approved.";
        return RedirectToAction(nameof(Approvals));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectAdmin(int id, string? reason)
    {
        var req = await _db.AdminApprovalRequests.Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == id && r.Status == "Pending");
        if (req?.User == null) { TempData["Error"] = "Request not found."; return RedirectToAction(nameof(Approvals)); }

        req.Status = "Rejected";
        req.ReviewedAt = DateTime.UtcNow;
        req.ReviewedByUserId = _users.GetUserId(User);
        req.RejectionReason = reason?.Trim();
        await _db.SaveChangesAsync();
        TempData["Success"] = "Registration request rejected.";
        return RedirectToAction(nameof(Approvals));
    }

    // ── AUDIT LOGS & IDS ───────────────────────────────────────────────
    public async Task<IActionResult> AuditLogs()
    {
        ViewData["Crumb"] = "Security Audit Logs";
        var logs = await _db.LoginAudits
            .Include(l => l.User)
            .OrderByDescending(l => l.AttemptedAt)
            .Take(500)
            .ToListAsync();

        // Run IDS analysis on the loaded window and persist newly detected anomalies
        var flags = IdsService.Analyse(logs);
        bool anyNew = false;
        foreach (var log in logs)
        {
            if (flags.TryGetValue(log.Id, out var flag) && log.AnomalyFlag != flag)
            {
                log.AnomalyFlag = flag;
                anyNew = true;
            }
        }
        if (anyNew) await _db.SaveChangesAsync();

        var vm = new AuditLogViewModel
        {
            Logs = logs,
            TotalAttempts = logs.Count,
            FailedAttempts = logs.Count(l => !l.Success),
            TotalAnomalies = logs.Count(l => l.AnomalyFlag != null)
        };
        return View(vm);
    }

    // ── SOCIETY MANAGEMENT ─────────────────────────────────────────────
    public async Task<IActionResult> Societies()
    {
        ViewData["Crumb"] = "All Societies";
        var societies = await _db.Societies.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
        return View(societies);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSociety(int id)
    {
        var society = await _db.Societies.FindAsync(id);
        if (society != null) { _db.Societies.Remove(society); await _db.SaveChangesAsync(); TempData["Success"] = "Society deleted."; }
        return RedirectToAction(nameof(Societies));
    }

    // ── HELPERS ────────────────────────────────────────────────────────
    private static List<SocietyCluster> BuildClusters(List<Society> societies)
    {
        var graph = new SocietyGraph();
        foreach (var s in societies)
        {
            var domains = (s.Domains ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(d => !d.Equals("To be confirmed", StringComparison.OrdinalIgnoreCase));
            graph.AddSociety(s.Id, s.Name, domains);
        }
        graph.BuildEdges();
        return graph.FindClusters();
    }
}
