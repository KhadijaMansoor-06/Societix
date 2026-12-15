using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;
using Societix.Services;

namespace Societix.Controllers;

[Authorize]
public class AttendanceController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public AttendanceController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users;
        _db = db;
    }

    // ── STUDENT: browse events and register ────────────────────────────
    [Authorize(Roles = "Student")]
    public async Task<IActionResult> Index()
    {
        ViewData["Crumb"] = "Event Attendance";
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var today = DateTime.Today;

        var events = await _db.Events
            .Include(e => e.Society)
            .Where(e => e.EventDate >= today)
            .OrderBy(e => e.EventDate)
            .ToListAsync();

        var myRegs = await _db.EventAttendances
            .Where(a => a.StudentId == uid)
            .ToListAsync();

        var vm = new MyAttendanceViewModel
        {
            Registrations = await _db.EventAttendances
                .Include(a => a.Event).ThenInclude(e => e!.Society)
                .Where(a => a.StudentId == uid)
                .OrderByDescending(a => a.RegisteredAt)
                .ToListAsync(),
            TotalRegistered = myRegs.Count,
            TotalAttended = myRegs.Count(r => r.Status == "CheckedIn")
        };

        ViewBag.UpcomingEvents = events;
        ViewBag.MyEventIds = myRegs.ToDictionary(r => r.EventId, r => r.Status);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Student")]
    public async Task<IActionResult> Register(int eventId)
    {
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var ev = await _db.Events.FindAsync(eventId);
        if (ev == null) return NotFound();

        var alreadyRegistered = await _db.EventAttendances
            .AnyAsync(a => a.EventId == eventId && a.StudentId == uid);
        if (alreadyRegistered)
        {
            TempData["Error"] = "You are already registered for this event.";
            return RedirectToAction(nameof(Index));
        }

        var existing = await _db.EventAttendances
            .Where(a => a.EventId == eventId)
            .ToListAsync();

        if (!AttendanceQueueService.CanRegister(existing))
        {
            TempData["Error"] = "This event has reached full capacity.";
            return RedirectToAction(nameof(Index));
        }

        var position = AttendanceQueueService.NextPosition(existing);
        _db.EventAttendances.Add(new EventAttendance
        {
            EventId = eventId,
            StudentId = uid,
            Status = "Registered",
            QueuePosition = position
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Registered for '{ev.Title}'! Your queue position: {position}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Student")]
    public async Task<IActionResult> CancelRegistration(int eventId)
    {
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var reg = await _db.EventAttendances
            .FirstOrDefaultAsync(a => a.EventId == eventId && a.StudentId == uid && a.Status == "Registered");
        if (reg != null)
        {
            _db.EventAttendances.Remove(reg);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Registration cancelled.";
        }
        return RedirectToAction(nameof(Index));
    }

    // ── ADMIN: manage attendance for own society events ────────────────
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Manage(int? eventId)
    {
        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        if (society == null) return Forbid();

        // If no eventId, show all events for the society so admin can pick one
        if (eventId == null)
        {
            ViewData["Crumb"] = "Event Attendance";
            var events = await _db.Events
                .Where(e => e.SocietyId == society.Id)
                .OrderByDescending(e => e.EventDate)
                .ToListAsync();
            ViewBag.Events = events;
            ViewBag.SocietyId = society.Id;
            return View("ManageSelect");
        }

        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == eventId && e.SocietyId == society.Id);
        if (ev == null) return NotFound();

        var attendees = await _db.EventAttendances
            .Include(a => a.Student)
            .Where(a => a.EventId == eventId)
            .OrderBy(a => a.QueuePosition)
            .ToListAsync();

        var summary = AttendanceQueueService.Summarise(attendees);
        ViewData["Crumb"] = "Manage Attendance";
        return View(new EventAttendanceViewModel
        {
            Event = ev,
            Attendees = attendees,
            RegisteredCount = summary.Registered,
            CheckedInCount = summary.CheckedIn,
            NoShowCount = summary.NoShow
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> CheckIn(int attendanceId, int eventId)
    {
        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        if (society == null) return Forbid();

        var record = await _db.EventAttendances
            .Include(a => a.Event)
            .FirstOrDefaultAsync(a => a.Id == attendanceId && a.Event!.SocietyId == society.Id);
        if (record != null)
        {
            record.Status = "CheckedIn";
            record.CheckedInAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Checked in.";
        }
        return RedirectToAction(nameof(Manage), new { eventId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> MarkNoShow(int attendanceId, int eventId)
    {
        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        if (society == null) return Forbid();

        var record = await _db.EventAttendances
            .Include(a => a.Event)
            .FirstOrDefaultAsync(a => a.Id == attendanceId && a.Event!.SocietyId == society.Id);
        if (record != null) { record.Status = "NoShow"; await _db.SaveChangesAsync(); }
        return RedirectToAction(nameof(Manage), new { eventId });
    }

    // ── ADMIN: member roster ───────────────────────────────────────────
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Members()
    {
        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        if (society == null) return Forbid();

        var members = await _db.MembershipApplications
            .Include(a => a.Student)
            .Where(a => a.SocietyId == society.Id && a.Status == "Accepted")
            .OrderBy(a => a.Student!.FullName)
            .ToListAsync();

        ViewData["Crumb"] = "Member Roster";
        ViewBag.SocietyName = society.Name;
        return View(members);
    }
}
