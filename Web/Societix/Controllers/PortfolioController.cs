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
public class PortfolioController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public PortfolioController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users;
        _db = db;
    }

    // ── STUDENT: my portfolio ─────────────────────────────────────────
    [Authorize(Roles = "Student")]
    public async Task<IActionResult> Index()
    {
        var me = (await _users.GetUserAsync(User))!;
        var skills = await _db.StudentSkills
            .Include(s => s.Society)
            .Where(s => s.StudentId == me.Id)
            .OrderBy(s => s.SkillName)
            .ToListAsync();

        // Build AVL tree and retrieve sorted skills
        var svc = new SkillService();
        foreach (var sk in skills) svc.Insert(sk);
        var sorted = svc.AllSorted();

        // Skill recommendations (ML: collaborative filtering)
        var allSkills = await _db.StudentSkills.AsNoTracking().ToListAsync();
        var acceptedSocieties = await _db.MembershipApplications
            .Where(a => a.StudentId == me.Id && a.Status == "Accepted")
            .Select(a => a.SocietyId)
            .ToListAsync();

        var recs = SkillService.Recommend(
            me.Id,
            allSkills,
            acceptedSocieties,
            sorted.Select(s => s.SkillName).ToList());

        var profBreakdown = sorted
            .GroupBy(s => s.Proficiency)
            .ToDictionary(g => g.Key, g => g.Count());

        // Accepted societies for the add-skill dropdown
        var mySocieties = await _db.MembershipApplications
            .Include(a => a.Society)
            .Where(a => a.StudentId == me.Id && a.Status == "Accepted")
            .Select(a => a.Society!)
            .Distinct()
            .ToListAsync();
        ViewBag.MySocieties = mySocieties;

        ViewData["Crumb"] = "My Skill Portfolio";
        return View(new PortfolioViewModel
        {
            Student = me,
            Skills = sorted,
            Recommendations = recs,
            TotalSkills = sorted.Count,
            EndorsedSkills = sorted.Count(s => s.IsEndorsed),
            ProficiencyBreakdown = profBreakdown
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Student")]
    public async Task<IActionResult> AddSkill(string skillName, string proficiency, string? source, int? societyId)
    {
        if (string.IsNullOrWhiteSpace(skillName))
        {
            TempData["Error"] = "Skill name is required.";
            return RedirectToAction(nameof(Index));
        }

        var me = (await _users.GetUserAsync(User))!;

        var duplicate = await _db.StudentSkills.AnyAsync(
            s => s.StudentId == me.Id &&
                 s.SkillName.ToLower() == skillName.Trim().ToLower());
        if (duplicate)
        {
            TempData["Error"] = "You already have this skill in your portfolio.";
            return RedirectToAction(nameof(Index));
        }

        _db.StudentSkills.Add(new StudentSkill
        {
            StudentId = me.Id,
            SkillName = skillName.Trim(),
            Proficiency = proficiency ?? "Beginner",
            Source = source?.Trim(),
            SocietyId = societyId
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Skill added to your portfolio.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Student")]
    public async Task<IActionResult> DeleteSkill(int id)
    {
        var me = (await _users.GetUserAsync(User))!;
        var skill = await _db.StudentSkills
            .FirstOrDefaultAsync(s => s.Id == id && s.StudentId == me.Id);
        if (skill != null) { _db.StudentSkills.Remove(skill); await _db.SaveChangesAsync(); TempData["Success"] = "Skill removed."; }
        return RedirectToAction(nameof(Index));
    }

    // ── ADMIN: endorse skills ─────────────────────────────────────────
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Endorse()
    {
        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        if (society == null) return Forbid();

        // Get IDs of all accepted members of this society
        var memberIds = await _db.MembershipApplications
            .Where(a => a.SocietyId == society.Id && a.Status == "Accepted")
            .Select(a => a.StudentId)
            .Distinct()
            .ToListAsync();

        // Load ALL skills belonging to accepted members of this society
        // (regardless of whether the skill's SocietyId is set — students may not pick a society when adding)
        var allSkills = await _db.StudentSkills
            .Include(s => s.Student)
            .Where(s => memberIds.Contains(s.StudentId))
            .OrderBy(s => s.Student!.FullName)
            .ThenBy(s => s.SkillName)
            .ToListAsync();

        ViewData["Crumb"] = "Endorse Skills";
        return View(new AdminEndorseViewModel
        {
            Society = society,
            PendingSkills = allSkills
                .Where(s => !s.IsEndorsed)
                .Select(s => new SkillWithStudent { Skill = s, Student = s.Student! })
                .ToList(),
            EndorsedSkills = allSkills
                .Where(s => s.IsEndorsed)
                .Select(s => new SkillWithStudent { Skill = s, Student = s.Student! })
                .ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> EndorseSkill(int id)
    {
        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        if (society == null) return Forbid();

        // Get accepted member IDs of this society
        var memberIds = await _db.MembershipApplications
            .Where(a => a.SocietyId == society.Id && a.Status == "Accepted")
            .Select(a => a.StudentId)
            .Distinct()
            .ToListAsync();

        // Find the skill — must belong to an accepted member of this society
        var skill = await _db.StudentSkills
            .FirstOrDefaultAsync(s => s.Id == id && memberIds.Contains(s.StudentId));

        if (skill != null)
        {
            skill.IsEndorsed = true;
            skill.EndorsedByUserId = adminUser.Id;
            // Link the skill to the endorsing society if not already set
            if (skill.SocietyId == null)
                skill.SocietyId = society.Id;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Skill '{skill.SkillName}' endorsed successfully.";
        }
        else
        {
            TempData["Error"] = "Skill not found or you don't have permission to endorse it.";
        }
        return RedirectToAction(nameof(Endorse));
    }
}
