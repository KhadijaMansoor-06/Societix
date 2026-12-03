using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;

namespace Societix.Controllers;

[Authorize(Roles = "Student")]
public class StudentsController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly ApplicationDbContext _db;

    public StudentsController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, ApplicationDbContext db)
    {
        _users = users;
        _signIn = signIn;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var me = (await _users.GetUserAsync(User))!;
        var apps = await _db.MembershipApplications.Where(a => a.StudentId == me.Id).ToListAsync();
        ViewData["Crumb"] = "My Profile";
        return View(new ProfileViewModel
        {
            FullName = me.FullName,
            Email = me.Email ?? "",
            UserName = me.UserName ?? "",
            JoinedOn = me.CreatedAt,
            Total = apps.Count,
            Accepted = apps.Count(a => a.Status == "Accepted"),
            Pending = apps.Count(a => a.Status == "Pending")
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(string fullName, string email)
    {
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        {
            TempData["Error"] = "Please enter a valid name and email.";
            return RedirectToAction(nameof(Profile));
        }
        var me = (await _users.GetUserAsync(User))!;
        me.FullName = fullName.Trim();
        var emailResult = await _users.SetEmailAsync(me, email.Trim());
        if (!emailResult.Succeeded)
        {
            TempData["Error"] = string.Join(" ", emailResult.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Profile));
        }
        await _users.UpdateAsync(me);
        TempData["Success"] = "Profile updated successfully.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
    {
        if (newPassword != confirmPassword)
        {
            TempData["Error"] = "New password and confirm password do not match.";
            return RedirectToAction(nameof(Profile));
        }
        var me = (await _users.GetUserAsync(User))!;
        var result = await _users.ChangePasswordAsync(me, currentPassword ?? "", newPassword ?? "");
        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(" ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Profile));
        }
        await _signIn.RefreshSignInAsync(me);
        TempData["Success"] = "Password changed successfully.";
        return RedirectToAction(nameof(Profile));
    }
}