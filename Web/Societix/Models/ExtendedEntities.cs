using System.ComponentModel.DataAnnotations;

namespace Societix.Models;

// ═══════════════════════════════════════════════════
// MODULE 1 – SUPER ADMIN PORTAL
// ═══════════════════════════════════════════════════

/// <summary>Log of every login attempt — feeds the IDS anomaly detector.</summary>
public class LoginAudit
{
    public int Id { get; set; }
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public bool Success { get; set; }
    public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;
    public string? AnomalyFlag { get; set; }   // null = clean, non-null = IDS description
}

/// <summary>Admin registration requests that await super-admin approval.</summary>
public class AdminApprovalRequest
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }
    public string SocietyName { get; set; } = string.Empty;
    public string VerificationDocumentPath { get; set; } = string.Empty;
    /// <summary>Pending / Approved / Rejected</summary>
    public string Status { get; set; } = "Pending";
    public string? ReviewedByUserId { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
}

// ═══════════════════════════════════════════════════
// MODULE 2 – MEMBER ROSTER & EVENT ATTENDANCE
// ═══════════════════════════════════════════════════

/// <summary>RSVP / attendance record for a society event.</summary>
public class EventAttendance
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public SocietyEvent? Event { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser? Student { get; set; }
    /// <summary>Registered / CheckedIn / NoShow</summary>
    public string Status { get; set; } = "Registered";
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
    public DateTime? CheckedInAt { get; set; }
    /// <summary>Queue position at time of registration (computed by QueueService).</summary>
    public int QueuePosition { get; set; }
}

// ═══════════════════════════════════════════════════
// MODULE 3 – SOCIETY BUDGET & FINANCE
// ═══════════════════════════════════════════════════

public class BudgetTransaction
{
    public int Id { get; set; }
    public int SocietyId { get; set; }
    public Society? Society { get; set; }
    /// <summary>Income / Expense</summary>
    public string Type { get; set; } = "Expense";
    public string Title { get; set; } = string.Empty;
    [Range(0.01, 10_000_000)]
    public decimal Amount { get; set; }
    /// <summary>Categories: Equipment / Events / Travel / Marketing / Prizes / Other</summary>
    public string Category { get; set; } = "Other";
    public string? Notes { get; set; }
    public DateTime TransactionDate { get; set; } = DateTime.UtcNow;
    public string RecordedByUserId { get; set; } = string.Empty;
    /// <summary>Flagged by anomaly detector if amount deviates significantly from category average.</summary>
    public bool IsAnomalous { get; set; }
    public string? AnomalyReason { get; set; }
}

// ═══════════════════════════════════════════════════
// MODULE 4 – CERTIFICATES & ACHIEVEMENTS
// ═══════════════════════════════════════════════════

public class Certificate
{
    public int Id { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser? Student { get; set; }
    public int SocietyId { get; set; }
    public Society? Society { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    /// <summary>Participation / Achievement / Leadership / Event</summary>
    public string Type { get; set; } = "Participation";
    /// <summary>SHA-256 hash of (StudentId + SocietyId + Title + IssuedAt) — used for public verification.</summary>
    public string VerificationCode { get; set; } = string.Empty;
    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
    public string IssuedByUserId { get; set; } = string.Empty;
    /// <summary>Revoked certificates stay in DB but are not publicly valid.</summary>
    public bool IsRevoked { get; set; }
}

// ═══════════════════════════════════════════════════
// MODULE 5 – NOTICE BOARD (Threaded Posts)
// ═══════════════════════════════════════════════════

public class NoticePost
{
    public int Id { get; set; }
    public int SocietyId { get; set; }
    public Society? Society { get; set; }
    public string AuthorId { get; set; } = string.Empty;
    public ApplicationUser? Author { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    /// <summary>General / Announcement / Discussion / Resource</summary>
    public string Tag { get; set; } = "General";
    public bool IsPinned { get; set; }
    /// <summary>Set if the post was flagged by the content filter.</summary>
    public bool IsFiltered { get; set; }
    public string? FilterReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<NoticeComment> Comments { get; set; } = new();
}

public class NoticeComment
{
    public int Id { get; set; }
    public int PostId { get; set; }
    public NoticePost? Post { get; set; }
    public int? ParentCommentId { get; set; }
    public NoticeComment? ParentComment { get; set; }
    public string AuthorId { get; set; } = string.Empty;
    public ApplicationUser? Author { get; set; }
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// ═══════════════════════════════════════════════════
// MODULE 6 – STUDENT SKILL PORTFOLIO
// ═══════════════════════════════════════════════════

public class StudentSkill
{
    public int Id { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public ApplicationUser? Student { get; set; }
    public string SkillName { get; set; } = string.Empty;
    /// <summary>Beginner / Intermediate / Advanced</summary>
    public string Proficiency { get; set; } = "Beginner";
    /// <summary>Free text: how the skill was gained (e.g., "Led social media for Computing Society").</summary>
    public string? Source { get; set; }
    public int? SocietyId { get; set; }
    public Society? Society { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
    /// <summary>Endorsed by an admin of the linked society.</summary>
    public bool IsEndorsed { get; set; }
    public string? EndorsedByUserId { get; set; }
}

// ═══════════════════════════════════════════════════════════════════
// MODULE B – STUDENT PLANNER
// ═══════════════════════════════════════════════════════════════════
public class StudentPlannerTask
{
    public int    Id         { get; set; }
    public string StudentId  { get; set; } = string.Empty;
    public ApplicationUser? Student { get; set; }
    public string Title      { get; set; } = string.Empty;
    public string Category   { get; set; } = "General";
    // 1=Critical, 2=High, 3=Medium, 4=Low, 5=Optional
    public int    Priority   { get; set; } = 3;
    public DateTime DueDate  { get; set; } = DateTime.UtcNow.AddDays(7);
    public bool   IsDone     { get; set; }
    public string? Note      { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
