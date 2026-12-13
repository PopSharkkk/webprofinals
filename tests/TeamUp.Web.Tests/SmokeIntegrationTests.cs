using System.Data.Common;
using System.Net;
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
    public async Task AppDbContext_EnablesSqliteForeignKeys()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        DbConnection connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using DbCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys;";
        object? result = await command.ExecuteScalarAsync();

        Assert.Equal(1L, Convert.ToInt64(result, System.Globalization.CultureInfo.InvariantCulture));
    }
}

public sealed class TeamUpWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(
        Path.GetTempPath(),
        $"teamup-test-{Guid.NewGuid():N}.db");

    public TeamUpWebApplicationFactory()
    {
        Environment.SetEnvironmentVariable("DB_PATH", _dbPath);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            Environment.SetEnvironmentVariable("DB_PATH", null);
            SqliteConnection.ClearAllPools();
            DeleteIfExists(_dbPath);
            DeleteIfExists($"{_dbPath}-wal");
            DeleteIfExists($"{_dbPath}-shm");
        }
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
