using Microsoft.Extensions.DependencyInjection;

namespace TeamUp.Web.Data;

/// <summary>
/// Initializes the SQLite database on application startup.
/// </summary>
public static class DbSeeder
{
    public static async Task EnsureInitializedAsync(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using AsyncServiceScope scope = services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Temporary Identity-only boot check; EF Core migrations will replace EnsureCreatedAsync
        // once the RedGate CDM/PDM schema is finalized.
        await db.Database.EnsureCreatedAsync();
    }
}
