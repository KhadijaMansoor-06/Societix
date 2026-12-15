using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Societix.Models;

namespace Societix.Data;

public static class UserSeeder
{
    public const string StudentPassword = "Student@123";
    public const string AdminPassword   = "Admin@123";

    private static readonly string[] First =
    {
        "Ali","Ahmed","Usman","Hassan","Hamza","Ibrahim","Omar","Bilal","Zain","Faisal",
        "Saad","Talha","Umair","Waleed","Asad","Raza","Kamran","Tariq","Imran","Muneeb",
        "Ayesha","Fatima","Maryam","Zainab","Sara","Hina","Nadia","Sana","Rabia","Amna",
        "Mehwish","Iqra","Maham","Sadia","Farah","Noor","Alisha","Bushra","Kiran","Saba",
        "Shahzaib","Daniyal","Jawad","Arslan","Farhan","Naeem","Kashif","Babar","Adeel","Ahsan",
        "Rimsha","Zara","Anum","Sidra","Sundas","Fiza","Huma","Lubna","Uzma","Tahira",
        "Waqas","Nasir","Sajid","Majid","Rafay","Dawood","Huzaifa","Yousuf","Suleman","Zeeshan",
        "Aneesa","Madiha","Nida","Rida","Urooj","Kinza","Aleena","Sumbal","Zarish","Tooba",
        "Shahzad","Furqan","Muzammil","Ghulam","Tahir","Farooq","Aamir","Ijaz","Jawwad","Nabeel",
        "Hafsa","Namra","Javeria","Rabail","Maheen","Anmol","Dua","Palwasha","Laiba","Areeba"
    };

    private static readonly string[] Last =
    {
        "Khan","Ahmed","Ali","Hassan","Hussain","Malik","Sheikh","Qureshi","Butt","Chaudhry",
        "Akhtar","Mirza","Baig","Siddiqui","Ansari","Abbasi","Hashmi","Raza","Shah","Nawaz",
        "Javed","Iqbal","Rehman","Aslam","Ramzan","Bhatti","Rana","Lodhi","Cheema","Gul",
        "Zahid","Mehmood","Latif","Rafique","Warsi","Shaikh","Aziz","Nazir","Zaidi","Dar",
        "Niazi","Khattak","Yusuf","Sultani","Tanveer","Pervez","Gillani","Farooq","Noor","Warraich"
    };

    private static readonly string[] Domains =
    {
        "Media","Events","Management","Technical","Design","Outreach","Research",
        "Web Development","Data Analysis","Photography","Content Writing","Social Media",
        "Teaching","Volunteering","Finance","Marketing","Competitive Programming"
    };

    private static readonly string[] Reasons =
    {
        "I want to develop my skills and contribute meaningfully to this society.",
        "I have always been passionate about this field and want to get involved.",
        "This society aligns perfectly with my academic and personal goals.",
        "I want to collaborate with like-minded students and grow professionally.",
        "Joining this society will help me build real-world experience.",
        "I am eager to participate in events and represent the society.",
        "I want to learn new skills and expand my network through this society.",
        "This society's activities match exactly what I want to pursue."
    };

    public static async Task SeedAsync(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        var rng = new Random(42);

        // ── STEP 1: Seed Admin accounts (1 per society) ───────────────
        var societies = await db.Societies.OrderBy(s => s.Id).ToListAsync();

        foreach (var society in societies)
        {
            // Already has an admin linked? verify user exists, skip if so
            if (!string.IsNullOrEmpty(society.AdminUserId))
            {
                var linked = await userManager.FindByIdAsync(society.AdminUserId);
                if (linked != null) continue;
                // User was deleted — re-create
            }

            // Build a safe, short username from society name
            var slug     = Slugify(society.Name, 30);
            var username = $"adm_{slug}";
            var email    = $"adm.{slug}@societix.edu";

            // Check if this admin already exists by username
            var existing = await userManager.FindByNameAsync(username);
            if (existing != null)
            {
                // Link it if not linked yet
                if (string.IsNullOrEmpty(society.AdminUserId))
                {
                    society.AdminUserId = existing.Id;
                    existing.SocietyName = society.Name;
                    await userManager.UpdateAsync(existing);
                    await db.SaveChangesAsync();
                }
                continue;
            }

            // Email might collide on truncation — append society id to guarantee uniqueness
            email = $"adm{society.Id}.{slug}@societix.edu";
            if (email.Length > 100) email = $"adm{society.Id}@societix.edu";

            var admin = new ApplicationUser
            {
                UserName       = username,
                Email          = email,
                FullName       = $"{society.Name} Admin",
                SocietyName    = society.Name,
                EmailConfirmed = true,
                CreatedAt      = DateTime.UtcNow.AddDays(-rng.Next(60, 400))
            };

            var result = await userManager.CreateAsync(admin, AdminPassword);
            if (!result.Succeeded)
            {
                // Last resort: try with society id suffix on username too
                admin.UserName = $"adm{society.Id}";
                admin.Email    = $"adm{society.Id}@societix.edu";
                result         = await userManager.CreateAsync(admin, AdminPassword);
                if (!result.Succeeded) continue;
            }

            await userManager.AddToRoleAsync(admin, "Admin");
            society.AdminUserId = admin.Id;
            await db.SaveChangesAsync();
        }

        // ── STEP 2: Seed 500 Student accounts ────────────────────────
        var existingStudents = await userManager.GetUsersInRoleAsync("Student");
        int needed = Math.Max(0, 500 - existingStudents.Count);

        var created = new List<ApplicationUser>();
        int tries   = 0;

        while (created.Count < needed && tries < needed * 5)
        {
            tries++;
            var fn  = First[rng.Next(First.Length)];
            var ln  = Last[rng.Next(Last.Length)];
            var num = rng.Next(10, 9999);

            var username = $"{fn.ToLower()}{ln.ToLower()}{num}";
            if (username.Length > 50) username = username[..50];
            var email = $"{username}@student.uet.edu.pk";
            if (email.Length > 100) email = email[..100];

            if (await userManager.FindByNameAsync(username) != null) continue;
            if (await userManager.FindByEmailAsync(email)   != null) continue;

            var student = new ApplicationUser
            {
                UserName       = username,
                Email          = email,
                FullName       = $"{fn} {ln}",
                EmailConfirmed = true,
                CreatedAt      = DateTime.UtcNow.AddDays(-rng.Next(1, 540))
            };

            var result = await userManager.CreateAsync(student, StudentPassword);
            if (!result.Succeeded) continue;

            await userManager.AddToRoleAsync(student, "Student");
            created.Add(student);
        }

        // ── STEP 3: Seed memberships ──────────────────────────────────
        // Reload societies and all students
        societies = await db.Societies.OrderBy(s => s.Id).ToListAsync();
        var allStudents = (await userManager.GetUsersInRoleAsync("Student")).ToList();
        if (!allStudents.Any()) return;

        // Load existing apps into a HashSet for O(1) duplicate check
        var existingApps = await db.MembershipApplications
            .Select(a => new { a.StudentId, SocId = (int)a.SocietyId })
            .ToListAsync();
        var appSet = new HashSet<(string sid, int socId)>(
            existingApps.Select(x => (x.StudentId, x.SocId)));

        // Current accepted count per society
        var acceptedMap = await db.MembershipApplications
            .Where(a => a.Status == "Accepted")
            .GroupBy(a => a.SocietyId)
            .Select(g => new { Id = g.Key, Cnt = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Cnt);

        var toInsert = new List<MembershipApplication>();

        // Shuffle students for fair distribution
        var shuffled = allStudents.OrderBy(_ => rng.Next()).ToList();

        // ── STEP 3A: Guarantee 25-30 Accepted per society ────────────
        int ptr = 0;
        foreach (var soc in societies)
        {
            int have   = acceptedMap.TryGetValue(soc.Id, out var v) ? v : 0;
            int target = rng.Next(25, 31);
            int want   = target - have;
            if (want <= 0) continue;

            int added = 0;
            for (int i = 0; i < shuffled.Count && added < want; i++)
            {
                var st = shuffled[(ptr + i) % shuffled.Count];
                if (appSet.Contains((st.Id, soc.Id))) continue;

                int daysAgo = rng.Next(5, 300);
                toInsert.Add(new MembershipApplication
                {
                    StudentId  = st.Id,
                    SocietyId  = soc.Id,
                    Domain     = Domains[rng.Next(Domains.Length)],
                    Reason     = Reasons[rng.Next(Reasons.Length)],
                    Status     = "Accepted",
                    AppliedAt  = DateTime.UtcNow.AddDays(-daysAgo),
                    ReviewedAt = DateTime.UtcNow.AddDays(-daysAgo + rng.Next(1, 4))
                });
                appSet.Add((st.Id, soc.Id));
                added++;
            }
            ptr = (ptr + added + 7) % shuffled.Count;
        }

        // Flush the accepted memberships first
        for (int i = 0; i < toInsert.Count; i += 300)
        {
            db.MembershipApplications.AddRange(toInsert.Skip(i).Take(300));
            await db.SaveChangesAsync();
        }
        toInsert.Clear();

        // Rebuild appSet to reflect just-inserted rows
        existingApps = await db.MembershipApplications
            .Select(a => new { a.StudentId, SocId = (int)a.SocietyId })
            .ToListAsync();
        appSet = new HashSet<(string, int)>(existingApps.Select(x => (x.StudentId, x.SocId)));

        // ── STEP 3B: Every student gets 2-3 total applications ────────
        // Count apps per student
        var appCountPerStudent = existingApps
            .GroupBy(x => x.StudentId)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var st in shuffled)
        {
            int have = appCountPerStudent.TryGetValue(st.Id, out var cnt) ? cnt : 0;
            if (have >= 3) continue;

            int want = rng.Next(2, 4) - have;
            if (want <= 0) continue;

            var candidates = societies
                .Where(s => !appSet.Contains((st.Id, s.Id)))
                .OrderBy(_ => rng.Next())
                .Take(want)
                .ToList();

            foreach (var soc in candidates)
            {
                int roll     = rng.Next(100);
                string status = roll < 50 ? "Accepted" : roll < 75 ? "Pending" : "Rejected";
                int daysAgo  = rng.Next(5, 400);

                toInsert.Add(new MembershipApplication
                {
                    StudentId  = st.Id,
                    SocietyId  = soc.Id,
                    Domain     = Domains[rng.Next(Domains.Length)],
                    Reason     = Reasons[rng.Next(Reasons.Length)],
                    Status     = status,
                    AppliedAt  = DateTime.UtcNow.AddDays(-daysAgo),
                    ReviewedAt = status == "Pending"
                                 ? null
                                 : DateTime.UtcNow.AddDays(-daysAgo + rng.Next(1, 6))
                });
                appSet.Add((st.Id, soc.Id));
            }
        }

        // Final flush
        for (int i = 0; i < toInsert.Count; i += 300)
        {
            db.MembershipApplications.AddRange(toInsert.Skip(i).Take(300));
            await db.SaveChangesAsync();
        }
    }

    // Max 'maxLen' chars, only letters/digits, underscores between words
    private static string Slugify(string name, int maxLen = 30)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in name.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c)) sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != '_') sb.Append('_');
        }
        var s = sb.ToString().Trim('_');
        return s.Length > maxLen ? s[..maxLen].TrimEnd('_') : s;
    }
}
