using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeamUp.Web.Data;
using TeamUp.Web.Domain;
using Xunit;

namespace TeamUp.Web.Tests;

public sealed class PostsAndRolesIntegrationTests : IClassFixture<TeamUpWebApplicationFactory>
{
    private readonly TeamUpWebApplicationFactory _factory;

    public PostsAndRolesIntegrationTests(TeamUpWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreatePost_PersistsPostOpenRolesAndRoleSkills()
    {
        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(client, "wistara");

        int csharpId;
        int sqliteId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            csharpId = await db.Skills.Where(s => s.Name == "C#").Select(s => s.Id).SingleAsync();
            sqliteId = await db.Skills.Where(s => s.Name == "SQLite").Select(s => s.Id).SingleAsync();
        }

        string uniqueTitle = $"Hackathon Squad {Guid.NewGuid():N}";
        HttpResponseMessage response = await TestHttpHelpers.PostFormAsync(
            client,
            "/Posts/Create",
            "/Posts/Create",
            [
                new("Title", uniqueTitle),
                new("Category", "hackathon"),
                new("EventName", "ITS Hackfest"),
                new("Status", "open"),
                new("Description", "Building a real-time team formation board with ASP.NET Core and SQLite."),
                new("Roles[0].Title", "Backend Engineer"),
                new("Roles[0].Description", "Design data model and services."),
                new("Roles[0].SlotCount", "2"),
                new("Roles[0].SelectedSkillIds[0]", csharpId.ToString(CultureInfo.InvariantCulture)),
                new("Roles[0].SelectedSkillIds[1]", sqliteId.ToString(CultureInfo.InvariantCulture)),
            ]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Posts/Details/", response.Headers.Location?.OriginalString, StringComparison.Ordinal);

        using IServiceScope verifyScope = _factory.Services.CreateScope();
        AppDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        ProjectPost? created = await verifyDb.ProjectPosts
            .AsNoTracking()
            .Include(p => p.OpenRoles)
            .ThenInclude(r => r.RoleSkills)
            .FirstOrDefaultAsync(p => p.Title == uniqueTitle);

        Assert.NotNull(created);
        Assert.Single(created.OpenRoles);
        OpenRole role = created.OpenRoles.Single();
        Assert.Equal("Backend Engineer", role.Title);
        Assert.Equal(2, role.SlotCount);
        Assert.Equal(2, role.RoleSkills.Count);
    }

    [Fact]
    public async Task ExplorePosts_FiltersAndClampsOutOfRangePages()
    {
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage filtered = await client.GetAsync(
            new Uri("/Posts?q=Transit&category=gemastik&skill=Python&status=open", UriKind.Relative));
        string filteredHtml = await filtered.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, filtered.StatusCode);
        Assert.Contains("Gemastik Smart Campus Transit Assistant", filteredHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Garuda Hacks Zero-Waste Canteen Exchange", filteredHtml, StringComparison.Ordinal);

        HttpResponseMessage lowPage = await client.GetAsync(new Uri("/Posts?page=0", UriKind.Relative));
        HttpResponseMessage highPage = await client.GetAsync(new Uri("/Posts?page=999", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, lowPage.StatusCode);
        Assert.Equal(HttpStatusCode.OK, highPage.StatusCode);
    }

    [Fact]
    public async Task Owner_CanEditPost_AddRole_DeleteRole_AndDeletePost()
    {
        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(client, "rinaltra");

        string title = $"Lifecycle Squad {Guid.NewGuid():N}";
        HttpResponseMessage createResponse = await TestHttpHelpers.PostFormAsync(
            client,
            "/Posts/Create",
            "/Posts/Create",
            [
                new("Title", title),
                new("Category", "pkm"),
                new("Status", "open"),
                new("Description", "Testing full owner CRUD lifecycle across post and open role endpoints."),
                new("Roles[0].Title", "Initial Designer"),
                new("Roles[0].SlotCount", "1"),
            ]);
        Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);

        int postId;
        int initialRoleId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            ProjectPost created = await db.ProjectPosts
                .AsNoTracking()
                .Include(p => p.OpenRoles)
                .SingleAsync(p => p.Title == title);
            postId = created.Id;
            initialRoleId = created.OpenRoles.Single().Id;
        }

        string updatedTitle = $"{title} Updated";
        HttpResponseMessage editResponse = await TestHttpHelpers.PostFormAsync(
            client,
            $"/Posts/Edit/{postId}",
            $"/Posts/Edit/{postId}",
            [
                new("Title", updatedTitle),
                new("Category", "pkm"),
                new("Status", "open"),
                new("Description", "Updated squad description with sufficient length for validation rules."),
                new("Roles[0].Id", initialRoleId.ToString(CultureInfo.InvariantCulture)),
                new("Roles[0].Title", "Initial Designer"),
                new("Roles[0].SlotCount", "1"),
                new("Roles[0].Status", "open"),
            ]);
        Assert.Equal(HttpStatusCode.Redirect, editResponse.StatusCode);

        HttpResponseMessage addRoleResponse = await TestHttpHelpers.PostFormAsync(
            client,
            $"/Posts/AddRole/{postId}",
            $"/Posts/Details/{postId}",
            [
                new("Title", "Pitch Lead"),
                new("Description", "Handle presentation deck."),
                new("SlotCount", "1"),
            ]);
        Assert.Equal(HttpStatusCode.Redirect, addRoleResponse.StatusCode);

        int addedRoleId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            ProjectPost post = await db.ProjectPosts.AsNoTracking().SingleAsync(p => p.Id == postId);
            Assert.Equal(updatedTitle, post.Title);

            addedRoleId = await db.OpenRoles
                .Where(r => r.ProjectPostId == postId && r.Title == "Pitch Lead")
                .Select(r => r.Id)
                .SingleAsync();
        }

        HttpResponseMessage deleteRoleResponse = await TestHttpHelpers.PostFormAsync(
            client,
            $"/Posts/DeleteRole/{addedRoleId}",
            $"/Posts/Details/{postId}",
            []);
        Assert.Equal(HttpStatusCode.Redirect, deleteRoleResponse.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.OpenRoles.AnyAsync(r => r.Id == addedRoleId));
        }

        HttpResponseMessage deletePostResponse = await TestHttpHelpers.PostFormAsync(
            client,
            $"/Posts/Delete/{postId}",
            $"/Posts/Details/{postId}",
            []);
        Assert.Equal(HttpStatusCode.Redirect, deletePostResponse.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.ProjectPosts.AnyAsync(p => p.Id == postId));
        }
    }

    [Fact]
    public async Task NonOwner_CannotEditDeleteOrModifyRolesOnAnotherUsersPost()
    {
        int targetPostId;
        int targetRoleId;
        string originalTitle;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            ProjectPost targetPost = await db.ProjectPosts
                .AsNoTracking()
                .Include(p => p.OpenRoles)
                .FirstAsync(p => p.Title == "Gemastik Smart Campus Transit Assistant");

            targetPostId = targetPost.Id;
            originalTitle = targetPost.Title;
            targetRoleId = targetPost.OpenRoles.First().Id;
        }

        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(client, "nadia.putri");

        HttpResponseMessage editResponse = await TestHttpHelpers.PostFormAsync(
            client,
            $"/Posts/Edit/{targetPostId}",
            "/Posts/Create",
            [
                new("Title", "Hijacked Title"),
                new("Category", "hackathon"),
                new("Status", "open"),
                new("Description", "Attempted unauthorized modification of another student's squad."),
            ]);
        Assert.Equal(HttpStatusCode.OK, editResponse.StatusCode);

        HttpResponseMessage addRoleResponse = await TestHttpHelpers.PostFormAsync(
            client,
            $"/Posts/AddRole/{targetPostId}",
            $"/Posts/Details/{targetPostId}",
            [
                new("Title", "Unauthorized Role"),
                new("SlotCount", "1"),
            ]);
        Assert.Equal(HttpStatusCode.Redirect, addRoleResponse.StatusCode);

        HttpResponseMessage deleteRoleResponse = await TestHttpHelpers.PostFormAsync(
            client,
            $"/Posts/DeleteRole/{targetRoleId}",
            $"/Posts/Details/{targetPostId}",
            []);
        Assert.Equal(HttpStatusCode.Redirect, deleteRoleResponse.StatusCode);

        HttpResponseMessage deletePostResponse = await TestHttpHelpers.PostFormAsync(
            client,
            $"/Posts/Delete/{targetPostId}",
            $"/Posts/Details/{targetPostId}",
            []);
        Assert.Equal(HttpStatusCode.Redirect, deletePostResponse.StatusCode);

        using IServiceScope verifyScope = _factory.Services.CreateScope();
        AppDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        ProjectPost? postAfter = await verifyDb.ProjectPosts
            .AsNoTracking()
            .Include(p => p.OpenRoles)
            .FirstOrDefaultAsync(p => p.Id == targetPostId);

        Assert.NotNull(postAfter);
        Assert.Equal(originalTitle, postAfter.Title);
        Assert.Contains(postAfter.OpenRoles, r => r.Id == targetRoleId);
        Assert.DoesNotContain(postAfter.OpenRoles, r => r.Title == "Unauthorized Role");
    }
}
