using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;

namespace Societix.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public AdminController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users;
        _db = db;
    }

    // Logged-in admin ki society
    private async Task<(ApplicationUser Me, Society Society)> Context()
    {
        var me = (await _users.GetUserAsync(User))!;

        // Primary lookup: by AdminUserId
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == me.Id);

        // Fallback: match by SocietyName (handles cases where link was not saved)
        if (society == null && !string.IsNullOrWhiteSpace(me.SocietyName))
        {
            society = await _db.Societies.FirstOrDefaultAsync(s => s.Name == me.SocietyName);
            if (society != null)
            {
                society.AdminUserId = me.Id;
                await _db.SaveChangesAsync();
            }
        }

        // Last resort: create a placeholder (preserves existing behaviour)
        if (society == null)
        {
            var name = !string.IsNullOrWhiteSpace(me.SocietyName) ? me.SocietyName : $"{me.UserName} Society";
            society = new Society { Name = name, AdminUserId = me.Id };
            _db.Societies.Add(society);
            await _db.SaveChangesAsync();
        }

        // Ensure SocietyName on the user is always in sync
        if (string.IsNullOrWhiteSpace(me.SocietyName) || me.SocietyName != society.Name)
        {
            me.SocietyName = society.Name;
            await _users.UpdateAsync(me);
        }

        return (me, society);
    }

    // ---------- DASHBOARD ----------
    public async Task<IActionResult> Index()
    {
        var (me, society) = await Context();

        var apps = await _db.MembershipApplications
            .Include(a => a.Student)
            .Where(a => a.SocietyId == society.Id)
            .OrderByDescending(a => a.AppliedAt)
            .ToListAsync();

        // ── Basic counts ─────────────────────────────────────────────
        int total    = apps.Count;
        int pending  = apps.Count(a => a.Status == "Pending");
        int accepted = apps.Count(a => a.Status == "Accepted");
        int rejected = apps.Count(a => a.Status == "Rejected");
        int decided  = accepted + rejected;
        double acceptRate = decided == 0 ? 0 : Math.Round(accepted * 100.0 / decided, 1);
        double rejectRate = decided == 0 ? 0 : Math.Round(rejected * 100.0 / decided, 1);

        int eventsTotal    = await _db.Events.CountAsync(e => e.SocietyId == society.Id);
        int upcomingEvents = await _db.Events.CountAsync(e => e.SocietyId == society.Id && e.EventDate >= DateTime.UtcNow);
        int announcements  = await _db.Announcements.CountAsync(a => a.SocietyId == society.Id);

        var upcomingList = await _db.Events
            .Where(e => e.SocietyId == society.Id && e.EventDate >= DateTime.UtcNow)
            .OrderBy(e => e.EventDate).Take(5).ToListAsync();

        // ── Monthly trend (6 months) ─────────────────────────────────
        var now   = DateTime.UtcNow;
        var start = new DateTime(now.Year, now.Month, 1).AddMonths(-5);
        var labels   = new string[6];
        var monthly  = new int[6];
        var monthlyA = new int[6];
        for (int i = 0; i < 6; i++)
        {
            var m = start.AddMonths(i);
            labels[i]   = m.ToString("MMM");
            monthly[i]  = apps.Count(a => a.AppliedAt.Year == m.Year && a.AppliedAt.Month == m.Month);
            monthlyA[i] = apps.Count(a => a.AppliedAt.Year == m.Year && a.AppliedAt.Month == m.Month && a.Status == "Accepted");
        }

        // ── Linear Regression forecast (ML concept) ──────────────────
        // y = slope*x + intercept over 6 monthly data points
        double xMean = 2.5, yMean = monthly.Average();
        double num = 0, den = 0;
        for (int i = 0; i < 6; i++) { num += (i - xMean) * (monthly[i] - yMean); den += (i - xMean) * (i - xMean); }
        double slope     = den == 0 ? 0 : num / den;
        double intercept = yMean - slope * xMean;
        double forecast  = Math.Max(0, Math.Round(slope * 6 + intercept, 1));

        // ── Spike detection (IDS/ML: Z-score) ────────────────────────
        bool   spike   = false;
        string spikeMsg = "";
        if (monthly.Any(v => v > 0))
        {
            double avg = monthly.Average();
            double sd  = Math.Sqrt(monthly.Average(v => (v - avg) * (v - avg)));
            int    cur = monthly[5];
            if (sd > 0.5 && (cur - avg) / sd > 2.0)
            {
                spike    = true;
                spikeMsg = $"This month ({labels[5]}) has {cur} applications — {((cur - avg) / sd):0.1}σ above average. Unusual activity detected.";
            }
        }

        // ── Domain frequency hashing (O(1) lookup) ───────────────────
        var domainHash = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in apps)
        {
            var key = string.IsNullOrWhiteSpace(a.Domain) ? "Other" : a.Domain.Trim();
            domainHash.TryGetValue(key, out int c);
            domainHash[key] = c + 1;
        }
        var domainTop = domainHash.OrderByDescending(kv => kv.Value)
                                  .Take(8)
                                  .ToDictionary(kv => kv.Key, kv => kv.Value);

        // ── Queue: pending in FIFO order (array-backed) ───────────────
        var pendingQueue = apps.Where(a => a.Status == "Pending")
                               .OrderBy(a => a.AppliedAt)
                               .Take(10).ToList();

        // ── Stack: last 8 admin actions (most-recent on top) ─────────
        var actionStack = new List<AdminActionItem>();
        foreach (var a in apps.Take(8))
        {
            actionStack.Add(new AdminActionItem
            {
                Icon = a.Status == "Accepted" ? "bi-check2-circle"
                     : a.Status == "Rejected" ? "bi-x-circle"
                     : "bi-file-earmark-plus",
                Text = a.Status == "Pending"
                     ? $"New application from {a.Student?.FullName}"
                     : $"Application {a.Status.ToLower()} — {a.Student?.FullName}",
                Time = TimeAgo(a.ReviewedAt ?? a.AppliedAt),
                Tone = a.Status == "Accepted" ? "teal"
                     : a.Status == "Rejected" ? "purple" : "blue"
            });
        }

        return View(new AdminDashboardViewModel
        {
            Admin        = me,
            Society      = society,
            Total        = total,
            Pending      = pending,
            Accepted     = accepted,
            Rejected     = rejected,
            Events       = eventsTotal,
            Announcements = announcements,
            UpcomingEvents = upcomingEvents,
            Members      = accepted,
            AcceptanceRate = acceptRate,
            RejectionRate  = rejectRate,
            MonthLabels   = labels,
            MonthApps     = monthly,
            MonthAccepted = monthlyA,
            ForecastNextMonth = forecast,
            TrendSlope    = slope,
            DomainCounts  = domainTop,
            StatusValues  = new[] { pending, accepted, rejected },
            PendingQueue  = pendingQueue,
            ActionStack   = actionStack,
            Recent        = apps.Take(20).ToList(),
            UpcomingEventList = upcomingList,
            SpikeDetected = spike,
            SpikeMessage  = spikeMsg
        });
    }

    private static string TimeAgo(DateTime utc)
    {
        var d = DateTime.UtcNow - utc;
        if (d.TotalMinutes < 1)  return "Just now";
        if (d.TotalHours   < 1)  return $"{(int)d.TotalMinutes}m ago";
        if (d.TotalDays    < 1)  return $"{(int)d.TotalHours}h ago";
        if (d.TotalDays    < 2)  return "Yesterday";
        return $"{(int)d.TotalDays}d ago";
    }

    // ── API endpoint: JSON stats for async polling (CN concept) ──────
    [HttpGet]
    public async Task<IActionResult> StatsJson()
    {
        var (_, society) = await Context();
        var apps = await _db.MembershipApplications
            .Where(a => a.SocietyId == society.Id)
            .Select(a => new { a.Status })
            .ToListAsync();
        return Json(new
        {
            total    = apps.Count,
            pending  = apps.Count(a => a.Status == "Pending"),
            accepted = apps.Count(a => a.Status == "Accepted"),
            rejected = apps.Count(a => a.Status == "Rejected"),
            upcoming = await _db.Events.CountAsync(e => e.SocietyId == society.Id && e.EventDate >= DateTime.UtcNow)
        });
    }

    // ── CSV export ───────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> ExportCsv()
    {
        var (_, society) = await Context();
        var apps = await _db.MembershipApplications.Include(a => a.Student)
            .Where(a => a.SocietyId == society.Id)
            .OrderByDescending(a => a.AppliedAt).ToListAsync();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Name,Username,Email,Domain,Status,AppliedAt,ReviewedAt");
        foreach (var a in apps)
            sb.AppendLine($"\"{a.Student?.FullName}\",\"{a.Student?.UserName}\",\"{a.Student?.Email}\"," +
                          $"\"{a.Domain}\",\"{a.Status}\"," +
                          $"\"{a.AppliedAt:dd MMM yyyy}\",\"{a.ReviewedAt?.ToString("dd MMM yyyy") ?? ""}\"");

        return File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()),
                    "text/csv", $"{society.Name}_applications_{DateTime.Today:yyyyMMdd}.csv");
    }

    // ---------- APPLICATIONS REVIEW ----------
    public async Task<IActionResult> Applications(string? status)
    {
        var (_, society) = await Context();
        var q = _db.MembershipApplications.Include(a => a.Student).Where(a => a.SocietyId == society.Id);
        if (!string.IsNullOrEmpty(status)) q = q.Where(a => a.Status == status);
        ViewBag.Status = status;
        ViewData["Crumb"] = "Review Applications";
        return View(await q.OrderByDescending(a => a.AppliedAt).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int id, string decision)
    {
        var (_, society) = await Context();
        var app = await _db.MembershipApplications.FirstOrDefaultAsync(a => a.Id == id && a.SocietyId == society.Id);
        if (app != null && (decision == "Accepted" || decision == "Rejected"))
        {
            app.Status = decision;
            app.ReviewedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Application {decision.ToLower()}.";
        }
        return RedirectToAction(nameof(Applications));
    }

    // ---------- EVENTS ----------
    public async Task<IActionResult> Events()
    {
        var (_, society) = await Context();
        ViewData["Crumb"] = "Manage Events";
        return View(await _db.Events.Where(e => e.SocietyId == society.Id).OrderByDescending(e => e.EventDate).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateEvent(string title, string venue, DateTime eventDate, string? description)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(venue))
        {
            TempData["Error"] = "Title and venue are required.";
            return RedirectToAction(nameof(Events));
        }
        var (_, society) = await Context();
        _db.Events.Add(new SocietyEvent
        {
            SocietyId = society.Id,
            Title = title.Trim(),
            Venue = venue.Trim(),
            EventDate = eventDate,
            Description = description?.Trim() ?? ""
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Event created.";
        return RedirectToAction(nameof(Events));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteEvent(int id)
    {
        var (_, society) = await Context();
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == id && e.SocietyId == society.Id);
        if (ev != null) { _db.Events.Remove(ev); await _db.SaveChangesAsync(); TempData["Success"] = "Event deleted."; }
        return RedirectToAction(nameof(Events));
    }

    // ---------- ANNOUNCEMENTS ----------
    public async Task<IActionResult> Announcements()
    {
        var (_, society) = await Context();
        ViewData["Crumb"] = "Manage Announcements";
        return View(await _db.Announcements.Where(a => a.SocietyId == society.Id).OrderByDescending(a => a.CreatedAt).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateAnnouncement(string title, string message, string category)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(message))
        {
            TempData["Error"] = "Title and message are required.";
            return RedirectToAction(nameof(Announcements));
        }
        var (_, society) = await Context();
        _db.Announcements.Add(new Announcement
        {
            SocietyId = society.Id,
            Title = title.Trim(),
            Message = message.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? "General" : category
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Announcement published.";
        return RedirectToAction(nameof(Announcements));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAnnouncement(int id)
    {
        var (_, society) = await Context();
        var a = await _db.Announcements.FirstOrDefaultAsync(x => x.Id == id && x.SocietyId == society.Id);
        if (a != null) { _db.Announcements.Remove(a); await _db.SaveChangesAsync(); TempData["Success"] = "Announcement deleted."; }
        return RedirectToAction(nameof(Announcements));
    }

    // ---------- MY SOCIETY ----------
    [HttpGet]
    public async Task<IActionResult> Society()
    {
        var (me, society) = await Context();
        ViewBag.Admin = me;
        ViewData["Crumb"] = "My Society";
        return View(society);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateSociety(string description, string activities, string domains, string eligibility, string recruitment)
    {
        var (_, society) = await Context();
        society.Description = description?.Trim() ?? "";
        society.Activities = activities?.Trim() ?? "";
        society.Domains = string.IsNullOrWhiteSpace(domains) ? "To be confirmed" : domains.Trim();
        society.Eligibility = string.IsNullOrWhiteSpace(eligibility) ? "UET students" : eligibility.Trim();
        society.Recruitment = string.IsNullOrWhiteSpace(recruitment) ? "To be confirmed" : recruitment.Trim();
        await _db.SaveChangesAsync();
        TempData["Success"] = "Society details updated.";
        return RedirectToAction(nameof(Society));
    }
}