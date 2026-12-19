using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
// HTTP client used to call the Societix API (our server)
builder.Services.AddHttpClient("SocietixApi", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5171/");
    c.Timeout = TimeSpan.FromSeconds(10);
});
// ---------- Database (SQL Server) ----------
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ---------- Identity (users, roles, password hashing) ----------
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Index";          // login nahi hai -> role selection page
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

var app = builder.Build();

// ---------- Startup par database + roles automatically ban jayein ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.Migrate();

    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var role in new[] { "Student", "Admin", "SuperAdmin" })
    {
        if (!await roleManager.RoleExistsAsync(role))
            await roleManager.CreateAsync(new IdentityRole(role));
    }

    // Create default SuperAdmin account if none exists
    var superAdminEmail = "superadmin@societix.edu";
    if (await userManager.FindByEmailAsync(superAdminEmail) == null)
    {
        var sa = new Societix.Models.ApplicationUser
        {
            UserName = "superadmin",
            Email = superAdminEmail,
            FullName = "Platform Administrator",
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow
        };
        var saResult = await userManager.CreateAsync(sa, "Admin@123");
        if (saResult.Succeeded)
            await userManager.AddToRoleAsync(sa, "SuperAdmin");
    }

    await SocietySeeder.SeedAsync(db);   // <-- NEW: adds the 42 societies and their domains
    
    // Seed users — wrapped in try-catch so app always starts even if seeding fails
    try
    {
        Console.WriteLine("[Seeder] Starting user seed...");
        await UserSeeder.SeedAsync(db, userManager, roleManager);
        Console.WriteLine("[Seeder] User seed complete.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Seeder] ERROR: {ex.Message}");
        Console.WriteLine(ex.StackTrace);
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();   // UseAuthorization se PEHLE
app.UseAuthorization();

// Logout ke baad Back button purane dashboard pages na dikhaye
app.Use(async (ctx, next) =>
{
    ctx.Response.OnStarting(() =>
    {
        if (ctx.User.Identity?.IsAuthenticated == true &&
            (ctx.Response.ContentType?.StartsWith("text/html") ?? false))
        {
            ctx.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
            ctx.Response.Headers["Pragma"] = "no-cache";
        }
        return Task.CompletedTask;
    });
    await next();
});

app.MapStaticAssets();

// Login / role selection page SAB SE PEHLE khulega
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();