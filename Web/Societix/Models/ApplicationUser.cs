using Microsoft.AspNetCore.Identity;

namespace Societix.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;

    // Admin-only fields
    public string? SocietyName { get; set; }
    public string? VerificationDocumentPath { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}