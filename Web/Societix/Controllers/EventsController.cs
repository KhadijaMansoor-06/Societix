using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;

namespace Societix.Controllers;

[Authorize]
public class EventsController : Controller
{
    private readonly ApplicationDbContext _db;
    public EventsController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var events = await _db.Events.Include(e => e.Society).OrderBy(e => e.EventDate).ToListAsync();
        ViewData["Crumb"] = "Events";
        return View(events);
    }
}