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
    public List<MembershipApplication> Recent { get; set; } = new();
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