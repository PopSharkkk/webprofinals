using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TeamUp.Web.Data;
using TeamUp.Web.Domain;
using TeamUp.Web.Services;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string configuredDbPath = builder.Configuration["DB_PATH"]
    ?? Environment.GetEnvironmentVariable("DB_PATH")
    ?? Path.Combine("data", "teamup.db");

string dbPath = Path.IsPathRooted(configuredDbPath)
    ? configuredDbPath
    : Path.GetFullPath(configuredDbPath, builder.Environment.ContentRootPath);

string? dbDirectory = Path.GetDirectoryName(dbPath);
if (!string.IsNullOrWhiteSpace(dbDirectory))
{
    Directory.CreateDirectory(dbDirectory);
}

string keysDirectory = Path.Combine(dbDirectory ?? builder.Environment.ContentRootPath, "keys");
Directory.CreateDirectory(keysDirectory);

builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDirectory))
    .SetApplicationName("TeamUp");

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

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
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.LoginPath = "/Account/Login";
});

builder.Services.AddScoped<ITeamUpQueryService, TeamUpQueryService>();
builder.Services.AddScoped<IPostService, PostService>();
builder.Services.AddScoped<IMatchmakingService, MatchmakingService>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddControllersWithViews();

WebApplication app = builder.Build();

await DbSeeder.EnsureInitializedAsync(app.Services);

app.UseForwardedHeaders();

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
