using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;

namespace Societix.Controllers;

[Authorize(Roles = "Student")]
public class ApplicationsController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public ApplicationsController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? societyId)
    {
        ViewBag.Societies = await _db.Societies.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
        ViewBag.SelectedId = societyId;
        ViewData["Crumb"] = "Membership Applications";
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(int societyId, string domain, string reason)
    {
        if (string.IsNullOrWhiteSpace(domain) || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10)
        {
            TempData["Error"] = "Please choose a domain and write a reason (at least 10 characters).";
            return RedirectToAction(nameof(Index), new { societyId });
        }

        var me = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FindAsync(societyId);
        if (society == null) return NotFound();

        var exists = await _db.MembershipApplications.AnyAsync(a =>
            a.StudentId == me.Id && a.SocietyId == societyId && (a.Status == "Pending" || a.Status == "Accepted"));
        if (exists)
        {
            TempData["Error"] = $"You already have an active application for {society.Name}.";
            return RedirectToAction(nameof(Track));
        }

        _db.MembershipApplications.Add(new MembershipApplication
        {
            StudentId = me.Id,
            SocietyId = societyId,
            Domain = domain.Trim(),
            Reason = reason.Trim()
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Application submitted to {society.Name}!";
        return RedirectToAction(nameof(Track));
    }

    [HttpGet]
    public async Task<IActionResult> Track()
    {
        var me = (await _users.GetUserAsync(User))!;
        var apps = await _db.MembershipApplications.Include(a => a.Society)
            .Where(a => a.StudentId == me.Id).OrderByDescending(a => a.AppliedAt).ToListAsync();
        ViewData["Crumb"] = "Application Tracking";
        return View(apps);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(int id)
    {
        var me = (await _users.GetUserAsync(User))!;
        var app = await _db.MembershipApplications.FirstOrDefaultAsync(a => a.Id == id && a.StudentId == me.Id && a.Status == "Pending");
        if (app != null)
        {
            _db.MembershipApplications.Remove(app);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Application withdrawn.";
        }
        return RedirectToAction(nameof(Track));
    }
}