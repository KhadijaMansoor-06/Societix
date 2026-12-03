using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;

namespace Societix.Controllers;

[Authorize]
public class DomainsController : Controller
{
    private readonly ApplicationDbContext _db;
    public DomainsController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var societies = await _db.Societies.AsNoTracking().ToListAsync();

        var map = new SortedDictionary<string, List<(int Id, string Name)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in societies)
        {
            foreach (var raw in s.Domains.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (raw.Equals("To be confirmed", StringComparison.OrdinalIgnoreCase)) continue;
                if (!map.ContainsKey(raw)) map[raw] = new();
                map[raw].Add((s.Id, s.Name));
            }
        }
        ViewBag.Map = map;
        ViewData["Crumb"] = "Domains Management";
        return View();
    }
}