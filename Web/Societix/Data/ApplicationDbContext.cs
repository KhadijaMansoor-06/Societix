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

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Society>().HasIndex(s => s.Name).IsUnique();

        builder.Entity<MembershipApplication>()
            .HasOne(a => a.Student).WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Announcement>()
            .HasOne(a => a.Society).WithMany().HasForeignKey(a => a.SocietyId).OnDelete(DeleteBehavior.SetNull);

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