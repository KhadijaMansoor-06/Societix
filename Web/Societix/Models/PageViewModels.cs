using System.ComponentModel.DataAnnotations;

namespace Societix.Models;

public class ActivityItem
{
    public string Icon { get; set; } = "bi-bell";
    public string Text { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
    public string Tone { get; set; } = "blue";
}

public class StudentDashboardViewModel
{
    public int TotalStudents { get; set; }
    public double StudentsGrowth { get; set; }
    public int TotalSocieties { get; set; }
    public int MyApplications { get; set; }
    public int UpcomingEvents { get; set; }
    public int Pending { get; set; }
    public int Accepted { get; set; }
    public int Rejected { get; set; }
    public List<SocietyEvent> Events { get; set; } = new();
    public List<Announcement> Announcements { get; set; } = new();
    public List<ActivityItem> Activity { get; set; } = new();
    public string[] MonthLabels { get; set; } = Array.Empty<string>();
    public int[] MonthValues { get; set; } = Array.Empty<int>();
}

public class AdminDashboardViewModel
{
    public ApplicationUser Admin { get; set; } = default!;
    public Society Society { get; set; } = default!;
    public int Total { get; set; }
    public int Pending { get; set; }
    public int Accepted { get; set; }
    public int Rejected { get; set; }
    public int Events { get; set; }
    public int Announcements { get; set; }
    public int UpcomingEvents { get; set; }
    public int Members { get; set; }
    public double AcceptanceRate { get; set; }
    public double RejectionRate { get; set; }
    // Trend: applications per month (last 6)
    public string[] MonthLabels { get; set; } = Array.Empty<string>();
    public int[] MonthApps { get; set; } = Array.Empty<int>();
    public int[] MonthAccepted { get; set; } = Array.Empty<int>();
    // Linear regression forecast (next month)
    public double ForecastNextMonth { get; set; }
    public double TrendSlope { get; set; }   // positive = growing
    // Domain breakdown (hashed frequency map)
    public Dictionary<string, int> DomainCounts { get; set; } = new();
    // Status distribution for doughnut
    public int[] StatusValues { get; set; } = Array.Empty<int>();
    // Queue: pending apps in FIFO order
    public List<MembershipApplication> PendingQueue { get; set; } = new();
    // Recent activity (stack – last 8 actions)
    public List<AdminActionItem> ActionStack { get; set; } = new();
    // All apps for search/filter table
    public List<MembershipApplication> Recent { get; set; } = new();
    // Upcoming events
    public List<SocietyEvent> UpcomingEventList { get; set; } = new();
    // Anomaly flag
    public bool SpikeDetected { get; set; }
    public string SpikeMessage { get; set; } = string.Empty;
}

public class AdminActionItem
{
    public string Icon { get; set; } = "bi-activity";
    public string Text { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
    public string Tone { get; set; } = "blue";
}

public class ProfileViewModel
{
    [Required(ErrorMessage = "Enter your full name.")]
    [StringLength(60, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    public string UserName { get; set; } = string.Empty;
    public DateTime JoinedOn { get; set; }
    public int Total { get; set; }
    public int Accepted { get; set; }
    public int Pending { get; set; }
}