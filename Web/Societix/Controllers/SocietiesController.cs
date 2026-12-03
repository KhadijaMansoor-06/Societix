// Replaces: Controllers/SocietiesController.cs
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;
using Societix.Services;

namespace Societix.Controllers;

[Authorize]
public class SocietiesController : Controller
{
    private readonly ApplicationDbContext _db;
    public SocietiesController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? search, string? category, string? domain, string? sort, int page = 1)
    {
        var data = await LoadAsync();
        var result = SocietyDirectory.Query(data, new SocietyQuery
        {
            Search = search, Category = category, Domain = domain, Sort = sort, Page = page
        });

        ViewData["Crumb"] = "Society Directory";
        return View(result);
    }

    public async Task<IActionResult> Details(int id)
    {
        var data = await LoadAsync();
        var cards = SocietyDirectory.BuildCards(data);
        var card = cards.FirstOrDefault(c => c.Society.Id == id);
        if (card == null) return NotFound();

        var today = DateTime.Today;
        var events = await _db.Events.AsNoTracking()
            .Where(e => e.SocietyId == id && e.EventDate >= today)
            .OrderBy(e => e.EventDate)
            .Select(e => new SocietyEventRow { Title = e.Title, Date = e.EventDate, Venue = e.Venue, Description = e.Description })
            .ToListAsync();

        ViewData["Crumb"] = "Society Details";
        return View(new SocietyDetailsViewModel
        {
            Card = card,
            Activities = SocietyDirectory.SplitList(card.Society.Activities),
            Events = events,
            Similar = SocietyDirectory.Similar(cards, card)
        });
    }

    /// <summary>Loads societies, application statistics, upcoming events and the signed-in student's own applications.</summary>
    private async Task<SocietyDirectoryData> LoadAsync()
    {
        var societies = await _db.Societies.AsNoTracking().ToListAsync();

        var apps = await _db.MembershipApplications.AsNoTracking()
            .Select(a => new { Sid = (int)a.SocietyId, a.StudentId, a.Status, a.AppliedAt })
            .ToListAsync();

        var since = DateTime.UtcNow.AddDays(-30);
        var stats = apps.GroupBy(a => a.Sid).ToDictionary(g => g.Key, g => new SocietyStats(
            g.Count(),
            g.Count(a => a.Status == "Accepted"),
            g.Count(a => a.Status == "Rejected"),
            g.Count(a => a.Status == "Pending"),
            g.Count(a => a.AppliedAt >= since)));

        // Students only: the best status they hold per society (Accepted beats Pending beats Rejected).
        var mine = new Dictionary<int, string>();
        if (User.IsInRole("Student"))
        {
            var uid = User.FindFirstValue(ClaimTypes.NameIdentifier);
            foreach (var g in apps.Where(a => a.StudentId == uid).GroupBy(a => a.Sid))
            {
                var statuses = g.Select(a => a.Status).ToList();
                mine[g.Key] = statuses.Contains("Accepted") ? "Accepted" : statuses.Contains("Pending") ? "Pending" : "Rejected";
            }
        }

        var today = DateTime.Today;
        var upcoming = await _db.Events.AsNoTracking()
            .Where(e => e.EventDate >= today)
            .Select(e => new { Sid = (int?)e.SocietyId, e.EventDate })
            .ToListAsync();
        var events = upcoming.Where(e => e.Sid.HasValue)
            .GroupBy(e => e.Sid!.Value)
            .ToDictionary(g => g.Key, g => (Next: g.Min(e => e.EventDate), Count: g.Count()));

        return new SocietyDirectoryData { Societies = societies, Stats = stats, Events = events, MyStatus = mine };
    }
}