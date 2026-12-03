// Put this file in: Data/SocietySeeder.cs
using Microsoft.EntityFrameworkCore;
using Societix.Models;
using Societix.Services;

namespace Societix.Data;

/// <summary>
/// Seeds the society catalogue. Safe to run on every start-up:
///  - societies are matched by name, so nothing is ever duplicated;
///  - societies that already exist keep their own name, description and other text;
///    only a missing category and fewer than 5 domains are filled in;
///  - one upcoming event is created for each society inserted by this run (never again afterwards).
/// </summary>
public static class SocietySeeder
{
    /// <summary>Set to false if you do not want sample events created for newly seeded societies.</summary>
    private static readonly bool SeedUpcomingEvents = true;

    public static async Task SeedAsync(ApplicationDbContext db)
    {
        var existing = (await db.Societies.ToListAsync())
            .GroupBy(s => (s.Name ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var inserted = new List<(Society Society, SeedSociety Seed)>();

        foreach (var seed in SocietySeedData.Societies)
        {
            if (existing.TryGetValue(seed.Name, out var current))
            {
                var domains = SocietyDirectory.SplitDomains(current.Domains);
                if (domains.Count < 5)
                {
                    foreach (var d in SocietyDirectory.SplitDomains(seed.Domains))
                        if (!domains.Contains(d, StringComparer.OrdinalIgnoreCase)) domains.Add(d);
                    current.Domains = string.Join(", ", domains);
                }
                if (string.IsNullOrWhiteSpace(current.Category) || current.Category == "General")
                    current.Category = seed.Category;
                continue;
            }

            var society = new Society
            {
                Name = seed.Name,
                Category = seed.Category,
                Description = seed.Description,
                Activities = seed.Activities,
                Domains = seed.Domains,
                Eligibility = seed.Eligibility,
                Recruitment = seed.Recruitment
            };
            db.Societies.Add(society);
            inserted.Add((society, seed));
        }

        await db.SaveChangesAsync();   // fills in the new Ids

        if (!SeedUpcomingEvents) return;

        var now = DateTime.UtcNow;
        for (int i = 0; i < inserted.Count; i++)
        {
            var (society, seed) = inserted[i];
            var date = DateTime.Today.AddDays(4 + (i * 3) % 45).AddHours(14);
            var title = seed.EventTitle;
            var description = $"{seed.EventTitle}, hosted by {seed.Name}. Open to UET students.";
            var venue = seed.EventVenue;
            var societyId = society.Id;

            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO Events (Title, Description, EventDate, Venue, SocietyId, CreatedAt) VALUES ({title}, {description}, {date}, {venue}, {societyId}, {now})");
        }
    }
}