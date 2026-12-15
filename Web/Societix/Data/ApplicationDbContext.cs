using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Societix.Models;

namespace Societix.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Society> Societies => Set<Society>();
    public DbSet<MembershipApplication> MembershipApplications => Set<MembershipApplication>();
    public DbSet<SocietyEvent> Events => Set<SocietyEvent>();
    public DbSet<Announcement> Announcements => Set<Announcement>();

    // ── New module tables ──────────────────────────────────────────────
    public DbSet<LoginAudit> LoginAudits => Set<LoginAudit>();
    public DbSet<AdminApprovalRequest> AdminApprovalRequests => Set<AdminApprovalRequest>();
    public DbSet<EventAttendance> EventAttendances => Set<EventAttendance>();
    public DbSet<BudgetTransaction> BudgetTransactions => Set<BudgetTransaction>();
    public DbSet<Certificate> Certificates => Set<Certificate>();
    public DbSet<NoticePost> NoticePosts => Set<NoticePost>();
    public DbSet<NoticeComment> NoticeComments => Set<NoticeComment>();
    public DbSet<StudentSkill> StudentSkills => Set<StudentSkill>();
    public DbSet<StudentPlannerTask> PlannerTasks => Set<StudentPlannerTask>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Society>().HasIndex(s => s.Name).IsUnique();

        builder.Entity<MembershipApplication>()
            .HasOne(a => a.Student).WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Announcement>()
            .HasOne(a => a.Society).WithMany().HasForeignKey(a => a.SocietyId).OnDelete(DeleteBehavior.SetNull);

        // ── Module 1: Login Audit & Admin Approvals ────────────────────
        builder.Entity<LoginAudit>()
            .HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId)
            .OnDelete(DeleteBehavior.SetNull).IsRequired(false);

        builder.Entity<AdminApprovalRequest>()
            .HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // ── Module 2: Event Attendance ─────────────────────────────────
        builder.Entity<EventAttendance>()
            .HasOne(a => a.Event).WithMany().HasForeignKey(a => a.EventId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<EventAttendance>()
            .HasOne(a => a.Student).WithMany().HasForeignKey(a => a.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<EventAttendance>()
            .HasIndex(a => new { a.EventId, a.StudentId }).IsUnique();

        // ── Module 3: Budget Transactions ─────────────────────────────
        builder.Entity<BudgetTransaction>()
            .HasOne(t => t.Society).WithMany().HasForeignKey(t => t.SocietyId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<BudgetTransaction>()
            .Property(t => t.Amount).HasColumnType("decimal(18,2)");

        // ── Module 4: Certificates ────────────────────────────────────
        builder.Entity<Certificate>()
            .HasOne(c => c.Student).WithMany().HasForeignKey(c => c.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Certificate>()
            .HasOne(c => c.Society).WithMany().HasForeignKey(c => c.SocietyId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Certificate>()
            .HasIndex(c => c.VerificationCode).IsUnique();

        // ── Module 5: Notice Board ────────────────────────────────────
        builder.Entity<NoticePost>()
            .HasOne(p => p.Society).WithMany().HasForeignKey(p => p.SocietyId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<NoticePost>()
            .HasOne(p => p.Author).WithMany().HasForeignKey(p => p.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<NoticeComment>()
            .HasOne(c => c.Post).WithMany(p => p.Comments).HasForeignKey(c => c.PostId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<NoticeComment>()
            .HasOne(c => c.Author).WithMany().HasForeignKey(c => c.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<NoticeComment>()
            .HasOne(c => c.ParentComment).WithMany().HasForeignKey(c => c.ParentCommentId)
            .OnDelete(DeleteBehavior.Restrict).IsRequired(false);

        // ── Module 6: Student Skills ──────────────────────────────────
        builder.Entity<StudentSkill>()
            .HasOne(s => s.Student).WithMany().HasForeignKey(s => s.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<StudentSkill>()
            .HasOne(s => s.Society).WithMany().HasForeignKey(s => s.SocietyId)
            .OnDelete(DeleteBehavior.SetNull).IsRequired(false);

        // Module B: Planner Tasks
        builder.Entity<StudentPlannerTask>()
            .HasOne(t => t.Student).WithMany().HasForeignKey(t => t.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        // Tumhari 5 existing societies (CreateTables.sql wala same data)
        builder.Entity<Society>().HasData(
            new Society { Id = 1, Name = "Music Society", Description = "Music, singing and musical events.", Activities = "Performances, music events", Domains = "Media, Events, Management" },
            new Society { Id = 2, Name = "Islamic Society", Description = "Islamic learning and community activities.", Activities = "Learning sessions, events", Domains = "Management, Media, Events" },
            new Society { Id = 3, Name = "AKS Society", Description = "Student collaboration and society activities.", Activities = "Events and student projects" },
            new Society { Id = 4, Name = "BDS Society", Description = "Student participation and collaborative activities.", Activities = "Events and teamwork" },
            new Society { Id = 5, Name = "IDS Spectrum Society", Description = "Data science, analytics and technical learning.", Activities = "Workshops, analytics projects", Domains = "Technical, Media, Management" }
        );
    }
}