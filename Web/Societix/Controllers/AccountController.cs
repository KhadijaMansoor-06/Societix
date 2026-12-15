using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;
using Societix.Services;

namespace Societix.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly IWebHostEnvironment _env;
    private readonly ApplicationDbContext _db;

    public AccountController(UserManager<ApplicationUser> users,
                             SignInManager<ApplicationUser> signIn,
                             IWebHostEnvironment env,
                             ApplicationDbContext db)
    {
        _users = users;
        _signIn = signIn;
        _env = env;
        _db = db;
    }

    // ── Helpers for audit logging ──────────────────────────────────────
    private string GetClientIp()
    {
        var forwarded = HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        return forwarded ?? HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private async Task RecordAuditAsync(string username, string role, bool success, string? userId = null)
    {
        var ip = GetClientIp();
        var recentByIp = await _db.LoginAudits
            .Where(l => l.IpAddress == ip)
            .OrderByDescending(l => l.AttemptedAt)
            .Take(20)
            .ToListAsync();

        var entry = new LoginAudit
        {
            UserId = string.IsNullOrEmpty(userId) ? null : userId,
            Username = username,
            Role = role,
            IpAddress = ip,
            Success = success,
            AttemptedAt = DateTime.UtcNow
        };
        entry.AnomalyFlag = IdsService.FlagSingle(entry, recentByIp);
        _db.LoginAudits.Add(entry);
        await _db.SaveChangesAsync();
    }

    private static string NormalizeRole(string? role) =>
        string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) ? "Admin"
        : string.Equals(role, "SuperAdmin", StringComparison.OrdinalIgnoreCase) ? "SuperAdmin"
        : "Student";

    private IActionResult GoToDashboard(string role) => role switch
    {
        "Admin" => RedirectToAction("Index", "Admin"),
        "SuperAdmin" => RedirectToAction("Index", "SuperAdmin"),
        _ => RedirectToAction("Index", "Home")
    };

    // ---------- STEP 1: Role selection ----------
    [HttpGet]
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            var r = User.IsInRole("SuperAdmin") ? "SuperAdmin" : User.IsInRole("Admin") ? "Admin" : "Student";
            return GoToDashboard(r);
        }
        return View();
    }

    // ---------- STEP 2: Login ----------
    [HttpGet]
    public IActionResult Login(string? role)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            var r = User.IsInRole("SuperAdmin") ? "SuperAdmin" : User.IsInRole("Admin") ? "Admin" : "Student";
            return GoToDashboard(r);
        }
        return View(new LoginViewModel { Role = NormalizeRole(role) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        var role = NormalizeRole(model.Role);
        model.Role = role;
        if (!ModelState.IsValid) return View(model);

        var user = await _users.FindByNameAsync(model.UserName.Trim());
        if (user == null || !await _users.IsInRoleAsync(user, role))
        {
            ModelState.AddModelError(string.Empty,
                $"No {role.ToLower()} account found with this username. Please register first.");
            return View(model);
        }

        var result = await _signIn.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            await RecordAuditAsync(model.UserName.Trim(), role, true, user.Id);
            return GoToDashboard(role);
        }

        await RecordAuditAsync(model.UserName.Trim(), role, false, user.Id);
        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "Too many failed attempts. Account locked for 5 minutes."
            : "Incorrect password. Please try again.");
        return View(model);
    }

    // ---------- STUDENT REGISTER ----------
    [HttpGet]
    public IActionResult RegisterStudent() => View(new RegisterStudentViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterStudent(RegisterStudentViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = new ApplicationUser
        {
            UserName = model.UserName.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            EmailConfirmed = true
        };

        var result = await _users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }

        await _users.AddToRoleAsync(user, "Student");
        TempData["Success"] = "Registration successful! Please login with your username and password.";
        return RedirectToAction(nameof(Login), new { role = "Student" });
    }

    // ---------- ADMIN REGISTER ----------
    [HttpGet]
    public IActionResult RegisterAdmin() => View(new RegisterAdminViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterAdmin(RegisterAdminViewModel model)
    {
        if (model.VerificationLetter != null)
        {
            var allowed = new[] { ".pdf", ".jpg", ".jpeg", ".png" };
            var ext = Path.GetExtension(model.VerificationLetter.FileName).ToLowerInvariant();
            if (!allowed.Contains(ext))
                ModelState.AddModelError(nameof(model.VerificationLetter), "Only PDF, JPG or PNG files are allowed.");
            else if (model.VerificationLetter.Length > 5 * 1024 * 1024)
                ModelState.AddModelError(nameof(model.VerificationLetter), "File size must be under 5 MB.");
        }

        var societyName = model.SocietyName?.Trim() ?? "";
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.Name == societyName);
        if (society?.AdminUserId != null)
            ModelState.AddModelError(nameof(model.SocietyName), "This society already has an admin registered.");

        if (!ModelState.IsValid) return View(model);

        // File wwwroot ke BAHAR save hoti hai taake publicly download na ho
        var folder = Path.Combine(_env.ContentRootPath, "App_Data", "verification");
        Directory.CreateDirectory(folder);
        var fileName = $"{Guid.NewGuid()}{Path.GetExtension(model.VerificationLetter.FileName).ToLowerInvariant()}";
        await using (var stream = System.IO.File.Create(Path.Combine(folder, fileName)))
        {
            await model.VerificationLetter.CopyToAsync(stream);
        }

        var user = new ApplicationUser
        {
            UserName = model.UserName.Trim(),
            Email = model.Email.Trim(),
            SocietyName = societyName,
            VerificationDocumentPath = fileName,
            EmailConfirmed = true
        };

        var result = await _users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            System.IO.File.Delete(Path.Combine(folder, fileName));
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }

        await _users.AddToRoleAsync(user, "Admin");

        // Society record link karo (ya nayi bana do)
        if (society == null)
        {
            society = new Society { Name = societyName, Description = "Society description coming soon." };
            _db.Societies.Add(society);
        }
        society.AdminUserId = user.Id;
        await _db.SaveChangesAsync();

        TempData["Success"] = "Society registered successfully! Please login with your username and password.";
        return RedirectToAction(nameof(Login), new { role = "Admin" });
    }

    // ---------- LOGOUT -> wapis pehla login (role) page ----------
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();
}