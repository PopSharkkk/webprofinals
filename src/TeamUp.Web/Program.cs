using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TeamUp.Web.Data;
using TeamUp.Web.Domain;
using TeamUp.Web.Services;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string dbPath = Environment.GetEnvironmentVariable("DB_PATH")
    ?? Path.Combine("data", "teamup.db");

string? dbDirectory = Path.GetDirectoryName(dbPath);
if (!string.IsNullOrWhiteSpace(dbDirectory))
{
    Directory.CreateDirectory(dbDirectory);
}

builder.Services.AddSingleton<SqliteForeignKeysInterceptor>();
builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
{
    SqliteForeignKeysInterceptor interceptor = serviceProvider.GetRequiredService<SqliteForeignKeysInterceptor>();
    options.UseSqlite($"Data Source={dbPath}")
           .AddInterceptors(interceptor);
});

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole<int>>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(1);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.LoginPath = "/Account/Login";
});

// TODO(Backend): Replace FrontendMockDataService singleton with scoped EF Core services backed by AppDbContext.
builder.Services.AddSingleton<FrontendMockDataService>();
builder.Services.AddControllersWithViews();

WebApplication app = builder.Build();

await DbSeeder.EnsureInitializedAsync(app.Services);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

await app.RunAsync();

public partial class Program
{
}
