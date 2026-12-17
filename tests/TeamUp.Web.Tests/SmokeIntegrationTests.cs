using System.Data.Common;
using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeamUp.Web.Data;
using Xunit;

namespace TeamUp.Web.Tests;

public sealed class SmokeIntegrationTests : IClassFixture<TeamUpWebApplicationFactory>
{
    private readonly TeamUpWebApplicationFactory _factory;

    public SmokeIntegrationTests(TeamUpWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetUp_ReturnsOkAndHealthyPayload()
    {
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(new Uri("/up", UriKind.Relative));
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("ok", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetHome_ReturnsOkAndRendersTeamUpShell()
    {
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(new Uri("/", UriKind.Relative));
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("TeamUp", html, StringComparison.Ordinal);
        Assert.Contains("C#", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AppDbContext_EnablesSqliteForeignKeysAndWalMode()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        DbConnection connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using DbCommand fkCommand = connection.CreateCommand();
        fkCommand.CommandText = "PRAGMA foreign_keys;";
        object? fkResult = await fkCommand.ExecuteScalarAsync();
        Assert.Equal(1L, Convert.ToInt64(fkResult, CultureInfo.InvariantCulture));

        await using DbCommand walCommand = connection.CreateCommand();
        walCommand.CommandText = "PRAGMA journal_mode;";
        object? walResult = await walCommand.ExecuteScalarAsync();
        Assert.Equal("wal", walResult?.ToString(), StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void Startup_CreatesDataProtectionKeysDirectory()
    {
        using HttpClient _ = _factory.CreateClient();
        Assert.True(Directory.Exists(_factory.KeysDirectory));
    }
}

public sealed class TeamUpWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        $"teamup-test-{Guid.NewGuid():N}");

    public string DbPath => Path.Combine(_tempDir, "teamup.db");

    public string KeysDirectory => Path.Combine(_tempDir, "keys");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("DB_PATH", DbPath);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_tempDir))
            {
                try
                {
                    Directory.Delete(_tempDir, recursive: true);
                }
                catch (IOException)
                {
                    // Best-effort cleanup if SQLite file handle is still closing on teardown.
                }
            }
        }
    }
}
