namespace Societix.Models;

public class Society
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public string Description { get; set; } = string.Empty;
    public string Activities { get; set; } = string.Empty;
    public string Domains { get; set; } = "To be confirmed";
    public string Eligibility { get; set; } = "UET students";
    public string Recruitment { get; set; } = "To be confirmed";
    public string? AdminUserId { get; set; }
}

public class MembershipApplication
{
    public int Id { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser? Student { get; set; }
    public int SocietyId { get; set; }
    public Society? Society { get; set; }
    public string Domain { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";   // Pending / Accepted / Rejected
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
}

public class SocietyEvent
{
    public int Id { get; set; }
    public int SocietyId { get; set; }
    public Society? Society { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Venue { get; set; } = string.Empty;
    public DateTime EventDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Announcement
{
    public int Id { get; set; }
    public int? SocietyId { get; set; }
    public Society? Society { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}