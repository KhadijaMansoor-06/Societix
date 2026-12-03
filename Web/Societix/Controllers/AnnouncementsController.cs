using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;

namespace Societix.Controllers;

[Authorize]
public class AnnouncementsController : Controller
{
    private readonly ApplicationDbContext _db;
    public AnnouncementsController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var list = await _db.Announcements.Include(a => a.Society).OrderByDescending(a => a.CreatedAt).ToListAsync();
        ViewData["Crumb"] = "Announcements";
        return View(list);
    }
}