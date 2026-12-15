using System.ComponentModel.DataAnnotations;

namespace Societix.Models;

// ══════════════════════════════════════════
// MODULE 1 – SUPER ADMIN VIEW MODELS
// ══════════════════════════════════════════

public class SuperAdminDashboardViewModel
{
    public int TotalStudents { get; set; }
    public int TotalAdmins { get; set; }
    public int TotalSocieties { get; set; }
    public int PendingApprovals { get; set; }
    public int TotalApplications { get; set; }
    public int AnomaliesThisWeek { get; set; }
    public List<AdminApprovalRequest> PendingRequests { get; set; } = new();
    public List<LoginAudit> RecentAuditLogs { get; set; } = new();
    public List<SocietyClusterItem> SocietyClusters { get; set; } = new();
    public List<Society> AllSocieties { get; set; } = new();
}

/// <summary>One BFS-discovered cluster of related societies (by shared domains).</summary>
public class SocietyClusterItem
{
    public int ClusterId { get; set; }
    public List<string> SocietyNames { get; set; } = new();
    public List<string> SharedDomains { get; set; } = new();
}

public class AuditLogViewModel
{
    public List<LoginAudit> Logs { get; set; } = new();
    public int TotalAnomalies { get; set; }
    public int TotalAttempts { get; set; }
    public int FailedAttempts { get; set; }
}

// ══════════════════════════════════════════
// MODULE 2 – ATTENDANCE VIEW MODELS
// ══════════════════════════════════════════

public class EventAttendanceViewModel
{
    public SocietyEvent Event { get; set; } = default!;
    public List<EventAttendance> Attendees { get; set; } = new();
    public int RegisteredCount { get; set; }
    public int CheckedInCount { get; set; }
    public int NoShowCount { get; set; }
    /// <summary>Remaining queue slots (from QueueService)</summary>
    public int QueuePosition { get; set; }
    public bool StudentAlreadyRegistered { get; set; }
    public string StudentStatus { get; set; } = string.Empty;
}

public class MyAttendanceViewModel
{
    public List<EventAttendance> Registrations { get; set; } = new();
    public int TotalRegistered { get; set; }
    public int TotalAttended { get; set; }
}

// ══════════════════════════════════════════
// MODULE 3 – FINANCE VIEW MODELS
// ══════════════════════════════════════════

public class BudgetDashboardViewModel
{
    public Society Society { get; set; } = default!;
    public decimal TotalIncome { get; set; }
    public decimal TotalExpense { get; set; }
    public decimal Balance => TotalIncome - TotalExpense;
    public List<BudgetTransaction> Transactions { get; set; } = new();
    public List<CategorySummary> CategoryBreakdown { get; set; } = new();
    public List<BudgetTransaction> Anomalies { get; set; } = new();
    public string[] MonthLabels { get; set; } = Array.Empty<string>();
    public decimal[] MonthIncome { get; set; } = Array.Empty<decimal>();
    public decimal[] MonthExpense { get; set; } = Array.Empty<decimal>();
}

public class CategorySummary
{
    public string Category { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int Count { get; set; }
}

// ══════════════════════════════════════════
// MODULE 4 – CERTIFICATE VIEW MODELS
// ══════════════════════════════════════════

public class CertificateDashboardViewModel
{
    public List<Certificate> Issued { get; set; } = new();
    public Society Society { get; set; } = default!;
    public List<ApplicationUser> AcceptedMembers { get; set; } = new();
}

public class MyCertificatesViewModel
{
    public List<Certificate> Certificates { get; set; } = new();
    public int Total { get; set; }
    public int Active { get; set; }
}

public class CertificateVerifyViewModel
{
    public string Code { get; set; } = string.Empty;
    public Certificate? Found { get; set; }
    public bool Searched { get; set; }
}

// ══════════════════════════════════════════
// MODULE 5 – NOTICE BOARD VIEW MODELS
// ══════════════════════════════════════════

public class NoticeBoardViewModel
{
    public List<NoticePost> Posts { get; set; } = new();
    public Society Society { get; set; } = default!;
    public bool CanPost { get; set; }
    public string? FilterTag { get; set; }
}

public class NoticePostDetailViewModel
{
    public NoticePost Post { get; set; } = default!;
    public List<CommentNode> CommentTree { get; set; } = new();
    public bool CanComment { get; set; }
}

/// <summary>Linked-list node used to render threaded comments as a tree.</summary>
public class CommentNode
{
    public NoticeComment Comment { get; set; } = default!;
    public CommentNode? Next { get; set; }   // next sibling
    public CommentNode? FirstChild { get; set; }   // first reply
    public List<CommentNode> Children => BuildChildren();

    private List<CommentNode> BuildChildren()
    {
        var list = new List<CommentNode>();
        var cur = FirstChild;
        while (cur != null) { list.Add(cur); cur = cur.Next; }
        return list;
    }
}

// ══════════════════════════════════════════
// MODULE 6 – SKILL PORTFOLIO VIEW MODELS
// ══════════════════════════════════════════

public class PortfolioViewModel
{
    public ApplicationUser Student { get; set; } = default!;
    public List<StudentSkill> Skills { get; set; } = new();
    public List<SkillRecommendation> Recommendations { get; set; } = new();
    public int TotalSkills { get; set; }
    public int EndorsedSkills { get; set; }
    public Dictionary<string, int> ProficiencyBreakdown { get; set; } = new();
}

public class SkillRecommendation
{
    public string SkillName { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public double Score { get; set; }
}

public class AdminEndorseViewModel
{
    public Society Society { get; set; } = default!;
    public List<SkillWithStudent> PendingSkills { get; set; } = new();
    public List<SkillWithStudent> EndorsedSkills { get; set; } = new();
}

public class SkillWithStudent
{
    public StudentSkill Skill { get; set; } = default!;
    public ApplicationUser Student { get; set; } = default!;
}

// ══════════════════════════════════════════
// MODULE B – PLANNER VIEW MODELS
// ══════════════════════════════════════════
public class PlannerViewModel
{
    public List<StudentPlannerTask>  AllTasks    { get; set; } = new();
    public List<Societix.Services.PlannerTask> Sorted  { get; set; } = new();
    public List<string>              Categories  { get; set; } = new();
    public int    Total    { get; set; }
    public int    Done     { get; set; }
    public int    Overdue  { get; set; }
    public double PoissonLambda   { get; set; }
    public string PoissonNarrative{ get; set; } = "";
}

// ══════════════════════════════════════════
// MODULE C – RECOMMENDATION VIEW MODELS
// ══════════════════════════════════════════
public class RecommendationViewModel
{
    public List<Societix.Services.SocietyRec> Recommendations { get; set; } = new();
    public int TotalSocieties     { get; set; }
    public int AlreadyApplied     { get; set; }
    public int AlreadyAccepted    { get; set; }
}
