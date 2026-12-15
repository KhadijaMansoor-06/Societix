using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;
using Societix.Services;

namespace Societix.Controllers;

[Authorize]
public class CertificatesController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public CertificatesController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users;
        _db = db;
    }

    // ── STUDENT: my certificates ───────────────────────────────────────
    [Authorize(Roles = "Student")]
    public async Task<IActionResult> Index()
    {
        var me = (await _users.GetUserAsync(User))!;
        var certs = await _db.Certificates
            .Include(c => c.Society)
            .Where(c => c.StudentId == me.Id)
            .OrderByDescending(c => c.IssuedAt)
            .ToListAsync();

        ViewData["Crumb"] = "My Certificates";
        return View(new MyCertificatesViewModel
        {
            Certificates = certs,
            Total = certs.Count,
            Active = certs.Count(c => !c.IsRevoked)
        });
    }

    // ── PUBLIC: verify a certificate by code ──────────────────────────
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Verify(string? code)
    {
        var vm = new CertificateVerifyViewModel { Code = code ?? "", Searched = !string.IsNullOrWhiteSpace(code) };

        if (vm.Searched)
        {
            vm.Found = await _db.Certificates
                .Include(c => c.Society)
                .Include(c => c.Student)
                .FirstOrDefaultAsync(c => c.VerificationCode == code!.Trim().ToUpperInvariant());

            // Double-check tamper integrity
            if (vm.Found != null && !CertificateService.Verify(vm.Found))
                vm.Found = null;
        }

        ViewData["Title"] = "Verify Certificate";
        return View(vm);
    }

    // ── ADMIN: issue certificates ──────────────────────────────────────
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Issue()
    {
        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        if (society == null) return Forbid();

        var members = await _db.MembershipApplications
            .Include(a => a.Student)
            .Where(a => a.SocietyId == society.Id && a.Status == "Accepted")
            .Select(a => a.Student!)
            .Distinct()
            .OrderBy(s => s.FullName)
            .ToListAsync();

        var issued = await _db.Certificates
            .Include(c => c.Student)
            .Where(c => c.SocietyId == society.Id)
            .OrderByDescending(c => c.IssuedAt)
            .ToListAsync();

        ViewData["Crumb"] = "Issue Certificates";
        return View(new CertificateDashboardViewModel
        {
            Society = society,
            AcceptedMembers = members,
            Issued = issued
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> IssueCertificate(
        string studentId, string title, string description, string type)
    {
        if (string.IsNullOrWhiteSpace(studentId) || string.IsNullOrWhiteSpace(title))
        {
            TempData["Error"] = "Student and title are required.";
            return RedirectToAction(nameof(Issue));
        }

        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        if (society == null) return Forbid();

        // Verify the student is an accepted member
        var isMember = await _db.MembershipApplications.AnyAsync(
            a => a.SocietyId == society.Id && a.StudentId == studentId && a.Status == "Accepted");
        if (!isMember)
        {
            TempData["Error"] = "The selected student is not an accepted member of your society.";
            return RedirectToAction(nameof(Issue));
        }

        var now = DateTime.UtcNow;
        var code = CertificateService.GenerateCode(studentId, society.Id, title.Trim(), now);

        // Guard against duplicate verification codes (extremely unlikely but safe)
        if (await _db.Certificates.AnyAsync(c => c.VerificationCode == code))
        {
            TempData["Error"] = "A certificate with this combination already exists.";
            return RedirectToAction(nameof(Issue));
        }

        var cert = new Certificate
        {
            StudentId = studentId,
            SocietyId = society.Id,
            Title = title.Trim(),
            Description = description?.Trim() ?? "",
            Type = type ?? "Participation",
            VerificationCode = code,
            IssuedAt = now,
            IssuedByUserId = adminUser.Id
        };

        _db.Certificates.Add(cert);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Certificate issued. Verification code: {code}";
        return RedirectToAction(nameof(Issue));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> RevokeCertificate(int id)
    {
        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        if (society == null) return Forbid();

        var cert = await _db.Certificates
            .FirstOrDefaultAsync(c => c.Id == id && c.SocietyId == society.Id);
        if (cert != null)
        {
            cert.IsRevoked = true;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Certificate revoked.";
        }
        return RedirectToAction(nameof(Issue));
    }
}
