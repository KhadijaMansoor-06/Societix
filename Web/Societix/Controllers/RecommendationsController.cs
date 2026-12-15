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
/// MODULE C — Society Recommendation Engine (Student)
/// DSA  : Graph (adjacency list) + BFS traversal, TF-IDF hashing
/// IDS  : Cosine similarity, collaborative filtering, domain scoring
/// CN   : HTTP Cache-Control, ETag, async JSON for live refresh
/// </summary>
[Authorize(Roles = "Student")]
public class RecommendationsController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public RecommendationsController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users; _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var me = (await _users.GetUserAsync(User))!;

        var allSocieties = await _db.Societies.AsNoTracking().ToListAsync();
        var myApps       = await _db.MembershipApplications
            .AsNoTracking()
            .Where(a => a.StudentId == me.Id)
            .ToListAsync();

        var recs = RecommendationEngine.Recommend(me.Id, allSocieties, myApps);

        // CN: Cache-Control — tell browser to cache for 5 minutes
        // The page data only changes when the student applies/withdraws
        Response.Headers.CacheControl = "private, max-age=300";

        ViewData["Crumb"] = "Society Recommendations";
        return View(new RecommendationViewModel
        {
            Recommendations = recs,
            TotalSocieties  = allSocieties.Count,
            AlreadyApplied  = myApps.Count,
            AlreadyAccepted = myApps.Count(a => a.Status == "Accepted")
        });
    }

    // ── Live refresh endpoint (async fetch, no page reload) ──────────
    // CN: HTTP GET + JSON, polled by JS every 2 minutes
    [HttpGet]
    public async Task<IActionResult> Refresh()
    {
        var me           = (await _users.GetUserAsync(User))!;
        var allSocieties = await _db.Societies.AsNoTracking().ToListAsync();
        var myApps       = await _db.MembershipApplications.AsNoTracking()
            .Where(a => a.StudentId == me.Id).ToListAsync();

        var recs = RecommendationEngine.Recommend(me.Id, allSocieties, myApps, take: 5);
        return Json(recs.Select(r => new { r.SocietyId, r.Name, r.Category, score = r.Score, r.Reason }));
    }
}
