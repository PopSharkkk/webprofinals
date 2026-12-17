using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeamUp.Web.Data;
using TeamUp.Web.Domain;
using Xunit;

namespace TeamUp.Web.Tests;

public sealed class AuthIntegrationTests : IClassFixture<TeamUpWebApplicationFactory>
{
    private readonly TeamUpWebApplicationFactory _factory;

    public AuthIntegrationTests(TeamUpWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Register_CreatesUserAndStudentProfile_AndRedirectsToDashboard()
    {
        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);
        string suffix = Guid.NewGuid().ToString("N")[..8];
        string username = $"student_{suffix}";
        string email = $"student.{suffix}@student.its.ac.id";
        string nrp = $"502525{suffix[..4]}";

        HttpResponseMessage response = await TestHttpHelpers.PostFormAsync(
            client,
            "/Account/Register",
            "/Account/Register",
            [
                new("FullName", "Budi Santoso"),
                new("Username", username),
                new("Email", email),
                new("Nrp", nrp),
                new("Major", "Informatics"),
                new("BatchYear", "2025"),
                new("Password", "Password123!"),
                new("ConfirmPassword", "Password123!"),
            ]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Dashboard", response.Headers.Location?.OriginalString);

        using IServiceScope scope = _factory.Services.CreateScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        ApplicationUser? user = await db.Users
            .AsNoTracking()
            .Include(u => u.StudentProfile)
            .FirstOrDefaultAsync(u => u.UserName == username);

        Assert.NotNull(user);
        Assert.Equal(email, user.Email);
        Assert.NotNull(user.LastLoginAt);
        Assert.NotNull(user.StudentProfile);
        Assert.Equal("Budi Santoso", user.StudentProfile.FullName);
        Assert.Equal(nrp, user.StudentProfile.Nrp);
    }

    [Theory]
    [InlineData("rinaltra", "unique1@student.its.ac.id", "5025259001", "username is already taken")]
    [InlineData("uniqueuser2", "rinaltra@student.its.ac.id", "5025259002", "email address is already registered")]
    [InlineData("uniqueuser3", "unique3@student.its.ac.id", "5025251024", "NRP is already registered")]
    public async Task Register_RejectsDuplicateUsernameEmailOrNrp(
        string username,
        string email,
        string nrp,
        string expectedErrorFragment)
    {
        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);

        HttpResponseMessage response = await TestHttpHelpers.PostFormAsync(
            client,
            "/Account/Register",
            "/Account/Register",
            [
                new("FullName", "Duplicate Test"),
                new("Username", username),
                new("Email", email),
                new("Nrp", nrp),
                new("BatchYear", "2025"),
                new("Password", "Password123!"),
                new("ConfirmPassword", "Password123!"),
            ]);

        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(expectedErrorFragment, html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("wistara")]
    [InlineData("wistara@student.its.ac.id")]
    public async Task Login_WithUsernameOrEmail_SucceedsAndUpdatesLastLoginAt(string identifier)
    {
        DateTime beforeLogin = DateTime.UtcNow.AddSeconds(-2);
        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);

        await TestHttpHelpers.SignInAsSeededUserAsync(client, identifier);

        HttpResponseMessage dashboardResponse = await client.GetAsync(new Uri("/Dashboard", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, dashboardResponse.StatusCode);

        using IServiceScope scope = _factory.Services.CreateScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ApplicationUser user = await db.Users.AsNoTracking().SingleAsync(u => u.UserName == "wistara");

        Assert.NotNull(user.LastLoginAt);
        Assert.True(user.LastLoginAt >= beforeLogin);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsValidationViewWithoutSession()
    {
        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);

        HttpResponseMessage response = await TestHttpHelpers.PostFormAsync(
            client,
            "/Account/Login",
            "/Account/Login",
            [
                new("EmailOrUsername", "nadia.putri"),
                new("Password", "WrongPassword123!"),
            ]);

        string html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Invalid email/username or password.", html, StringComparison.Ordinal);

        HttpResponseMessage protectedResponse = await client.GetAsync(new Uri("/Dashboard", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Redirect, protectedResponse.StatusCode);
        Assert.Contains("/Account/Login", protectedResponse.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Logout_ClearsAuthenticationCookie()
    {
        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(client, "rinaltra");

        HttpResponseMessage logoutResponse = await TestHttpHelpers.PostFormAsync(
            client,
            "/Account/Logout",
            "/Dashboard",
            []);

        Assert.Equal(HttpStatusCode.Redirect, logoutResponse.StatusCode);

        HttpResponseMessage dashboardResponse = await client.GetAsync(new Uri("/Dashboard", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Redirect, dashboardResponse.StatusCode);
        Assert.Contains("/Account/Login", dashboardResponse.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/Dashboard")]
    [InlineData("/Posts/Create")]
    [InlineData("/Profile/Edit")]
    public async Task ProtectedEndpoints_RedirectUnauthenticatedUsersToLogin(string path)
    {
        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);

        HttpResponseMessage response = await client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DemoLogin_SignsInRinaltraAndRedirectsToDashboard()
    {
        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);

        HttpResponseMessage response = await TestHttpHelpers.PostFormAsync(
            client,
            "/Account/DemoLogin",
            "/Account/Login",
            []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Dashboard", response.Headers.Location?.OriginalString);

        HttpResponseMessage profileResponse = await client.GetAsync(new Uri("/Profile", UriKind.Relative));
        string html = await profileResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);
        Assert.Contains("Rinaltra Nabasa Simanungkalit", html, StringComparison.Ordinal);
    }
}
