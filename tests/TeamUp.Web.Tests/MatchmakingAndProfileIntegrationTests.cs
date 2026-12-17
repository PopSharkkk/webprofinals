using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeamUp.Web.Data;
using TeamUp.Web.Domain;
using Xunit;

namespace TeamUp.Web.Tests;

public sealed class MatchmakingAndProfileIntegrationTests : IClassFixture<TeamUpWebApplicationFactory>
{
    private readonly TeamUpWebApplicationFactory _factory;

    public MatchmakingAndProfileIntegrationTests(TeamUpWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ToggleBookmark_SavesAndUnsavesPost()
    {
        int postId;
        int wistaraId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            wistaraId = await db.Users.Where(u => u.UserName == "wistara").Select(u => u.Id).SingleAsync();
            postId = await db.ProjectPosts
                .Where(p => p.Title == "Garuda Hacks Zero-Waste Canteen Exchange")
                .Select(p => p.Id)
                .SingleAsync();
        }

        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(client, "wistara");

        HttpResponseMessage saveResponse = await TestHttpHelpers.PostFormAsync(
            client,
            $"/Posts/ToggleBookmark/{postId}",
            $"/Posts/Details/{postId}",
            []);
        Assert.Equal(HttpStatusCode.Redirect, saveResponse.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(await db.Bookmarks.AnyAsync(b => b.UserId == wistaraId && b.ProjectPostId == postId));
        }

        HttpResponseMessage unsaveResponse = await TestHttpHelpers.PostFormAsync(
            client,
            $"/Posts/ToggleBookmark/{postId}",
            $"/Posts/Details/{postId}",
            []);
        Assert.Equal(HttpStatusCode.Redirect, unsaveResponse.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.Bookmarks.AnyAsync(b => b.UserId == wistaraId && b.ProjectPostId == postId));
        }
    }

    [Fact]
    public async Task JoinRequestLifecycle_ApplyBlockDuplicateAcceptFillsRole_AndWithdrawAllowsReapply()
    {
        // Wistara creates a fresh post with two 1-slot roles so this test is self-contained.
        using HttpClient ownerClient = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(ownerClient, "wistara");

        string squadTitle = $"Matchmaking Squad {Guid.NewGuid():N}";
        HttpResponseMessage createResponse = await TestHttpHelpers.PostFormAsync(
            ownerClient,
            "/Posts/Create",
            "/Posts/Create",
            [
                new("Title", squadTitle),
                new("Category", "hackathon"),
                new("Status", "open"),
                new("Description", "Testing join request submission, duplicate guard, accept auto-fill, and withdraw."),
                new("Roles[0].Title", "Frontend Dev"),
                new("Roles[0].SlotCount", "1"),
                new("Roles[1].Title", "ML Engineer"),
                new("Roles[1].SlotCount", "1"),
            ]);
        Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);

        int postId;
        int frontendRoleId;
        int mlRoleId;
        int nadiaId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            ProjectPost post = await db.ProjectPosts
                .AsNoTracking()
                .Include(p => p.OpenRoles)
                .SingleAsync(p => p.Title == squadTitle);
            postId = post.Id;
            frontendRoleId = post.OpenRoles.Single(r => r.Title == "Frontend Dev").Id;
            mlRoleId = post.OpenRoles.Single(r => r.Title == "ML Engineer").Id;
            nadiaId = await db.Users.Where(u => u.UserName == "nadia.putri").Select(u => u.Id).SingleAsync();
        }

        // Owner cannot apply to their own role.
        HttpResponseMessage selfApplyResponse = await TestHttpHelpers.PostFormAsync(
            ownerClient,
            "/Posts/Apply",
            $"/Posts/Details/{postId}",
            [
                new("ProjectPostId", postId.ToString(CultureInfo.InvariantCulture)),
                new("OpenRoleId", frontendRoleId.ToString(CultureInfo.InvariantCulture)),
                new("Message", "I am the owner trying to apply to my own squad role."),
            ]);
        Assert.Equal(HttpStatusCode.Redirect, selfApplyResponse.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.JoinRequests.AnyAsync(jr => jr.OpenRoleId == frontendRoleId));
        }

        // Nadia applies to Frontend Dev.
        using HttpClient applicantClient = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(applicantClient, "nadia.putri");

        HttpResponseMessage applyResponse = await TestHttpHelpers.PostFormAsync(
            applicantClient,
            "/Posts/Apply",
            $"/Posts/Details/{postId}",
            [
                new("ProjectPostId", postId.ToString(CultureInfo.InvariantCulture)),
                new("OpenRoleId", frontendRoleId.ToString(CultureInfo.InvariantCulture)),
                new("Message", "I can lead the Figma design and frontend implementation."),
            ]);
        Assert.Equal(HttpStatusCode.Redirect, applyResponse.StatusCode);

        // Duplicate active application to the same role is blocked.
        HttpResponseMessage duplicateResponse = await TestHttpHelpers.PostFormAsync(
            applicantClient,
            "/Posts/Apply",
            $"/Posts/Details/{postId}",
            [
                new("ProjectPostId", postId.ToString(CultureInfo.InvariantCulture)),
                new("OpenRoleId", frontendRoleId.ToString(CultureInfo.InvariantCulture)),
                new("Message", "Submitting a second pending application for the same role."),
            ]);
        Assert.Equal(HttpStatusCode.Redirect, duplicateResponse.StatusCode);

        int frontendRequestId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            List<JoinRequest> requests = await db.JoinRequests
                .Where(jr => jr.OpenRoleId == frontendRoleId && jr.ApplicantId == nadiaId)
                .ToListAsync();
            Assert.Single(requests);
            Assert.Equal("pending", requests[0].Status);
            frontendRequestId = requests[0].Id;
        }

        // Non-owner (Rafi) cannot accept Nadia's request.
        using HttpClient outsiderClient = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(outsiderClient, "rafi.pratama");
        HttpResponseMessage unauthorizedAccept = await TestHttpHelpers.PostFormAsync(
            outsiderClient,
            $"/Dashboard/AcceptRequest/{frontendRequestId}",
            "/Dashboard",
            []);
        Assert.Equal(HttpStatusCode.Redirect, unauthorizedAccept.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            JoinRequest req = await db.JoinRequests.AsNoTracking().SingleAsync(jr => jr.Id == frontendRequestId);
            Assert.Equal("pending", req.Status);
        }

        // Owner (Wistara) accepts Nadia's request -> role becomes filled.
        HttpResponseMessage acceptResponse = await TestHttpHelpers.PostFormAsync(
            ownerClient,
            $"/Dashboard/AcceptRequest/{frontendRequestId}",
            "/Dashboard",
            []);
        Assert.Equal(HttpStatusCode.Redirect, acceptResponse.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            JoinRequest req = await db.JoinRequests.AsNoTracking().SingleAsync(jr => jr.Id == frontendRequestId);
            OpenRole role = await db.OpenRoles.AsNoTracking().SingleAsync(r => r.Id == frontendRoleId);
            Assert.Equal("accepted", req.Status);
            Assert.NotNull(req.ReviewedAt);
            Assert.Equal("filled", role.Status);
        }

        // Nadia applies to ML Engineer, withdraws it, and can re-apply.
        await TestHttpHelpers.PostFormAsync(
            applicantClient,
            "/Posts/Apply",
            $"/Posts/Details/{postId}",
            [
                new("ProjectPostId", postId.ToString(CultureInfo.InvariantCulture)),
                new("OpenRoleId", mlRoleId.ToString(CultureInfo.InvariantCulture)),
                new("Message", "First ML pitch before withdrawing."),
            ]);

        int mlRequestId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            mlRequestId = await db.JoinRequests
                .Where(jr => jr.OpenRoleId == mlRoleId && jr.ApplicantId == nadiaId)
                .Select(jr => jr.Id)
                .SingleAsync();
        }

        HttpResponseMessage withdrawResponse = await TestHttpHelpers.PostFormAsync(
            applicantClient,
            $"/Dashboard/WithdrawRequest/{mlRequestId}",
            "/Dashboard",
            []);
        Assert.Equal(HttpStatusCode.Redirect, withdrawResponse.StatusCode);

        await TestHttpHelpers.PostFormAsync(
            applicantClient,
            "/Posts/Apply",
            $"/Posts/Details/{postId}",
            [
                new("ProjectPostId", postId.ToString(CultureInfo.InvariantCulture)),
                new("OpenRoleId", mlRoleId.ToString(CultureInfo.InvariantCulture)),
                new("Message", "Second ML pitch after withdrawing the first."),
            ]);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            List<JoinRequest> mlRequests = await db.JoinRequests
                .AsNoTracking()
                .Where(jr => jr.OpenRoleId == mlRoleId && jr.ApplicantId == nadiaId)
                .OrderBy(jr => jr.Id)
                .ToListAsync();

            Assert.Equal(2, mlRequests.Count);
            Assert.Equal("withdrawn", mlRequests[0].Status);
            Assert.Equal("pending", mlRequests[1].Status);
        }
    }

    [Fact]
    public async Task ProfileEdit_UpdatesSkillsMatrix_AndRejectsDuplicateNrp()
    {
        using HttpClient client = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(client, "rafi.pratama");

        int pythonSkillId;
        int rafiId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            pythonSkillId = await db.Skills.Where(s => s.Name == "Python").Select(s => s.Id).SingleAsync();
            rafiId = await db.Users.Where(u => u.UserName == "rafi.pratama").Select(u => u.Id).SingleAsync();
        }

        // Duplicate NRP belonging to rinaltra (5025251024) must be rejected.
        HttpResponseMessage duplicateNrpResponse = await TestHttpHelpers.PostFormAsync(
            client,
            "/Profile/Edit",
            "/Profile/Edit",
            [
                new("FullName", "Rafi Pratama Wijaya"),
                new("Nrp", "5025251024"),
                new("Major", "Informatics"),
                new("BatchYear", "2024"),
                new("Bio", "Trying another student's NRP."),
                new("IsOpenToTeam", "true"),
            ]);
        string errorHtml = await duplicateNrpResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, duplicateNrpResponse.StatusCode);
        Assert.Contains("NRP is already registered", errorHtml, StringComparison.OrdinalIgnoreCase);

        // Valid update with skill proficiency.
        HttpResponseMessage updateResponse = await TestHttpHelpers.PostFormAsync(
            client,
            "/Profile/Edit",
            "/Profile/Edit",
            [
                new("FullName", "Rafi Pratama Wijaya"),
                new("Nrp", "5025241042"),
                new("Major", "Informatics"),
                new("BatchYear", "2024"),
                new("Bio", "Updated bio for integration verification."),
                new("GitHubUrl", "https://github.com/rafi-updated"),
                new("IsOpenToTeam", "true"),
                new("Skills[0].SkillId", pythonSkillId.ToString(CultureInfo.InvariantCulture)),
                new("Skills[0].IsSelected", "true"),
                new("Skills[0].Proficiency", "advanced"),
            ]);
        Assert.Equal(HttpStatusCode.Redirect, updateResponse.StatusCode);

        using IServiceScope verifyScope = _factory.Services.CreateScope();
        AppDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        StudentProfile profile = await verifyDb.StudentProfiles
            .AsNoTracking()
            .Include(p => p.StudentSkills)
            .SingleAsync(p => p.UserId == rafiId);

        Assert.Equal("Updated bio for integration verification.", profile.Bio);
        Assert.Equal("https://github.com/rafi-updated", profile.GitHubUrl);
        Assert.Single(profile.StudentSkills);
        Assert.Equal(pythonSkillId, profile.StudentSkills.Single().SkillId);
        Assert.Equal("advanced", profile.StudentSkills.Single().Proficiency);
    }

    [Fact]
    public async Task DeletingPost_CascadesToRolesSkillsJoinRequestsAndBookmarks()
    {
        using HttpClient ownerClient = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(ownerClient, "wistara");

        int csharpId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            csharpId = await db.Skills.Where(s => s.Name == "C#").Select(s => s.Id).SingleAsync();
        }

        string title = $"Cascade Post {Guid.NewGuid():N}";
        await TestHttpHelpers.PostFormAsync(
            ownerClient,
            "/Posts/Create",
            "/Posts/Create",
            [
                new("Title", title),
                new("Category", "course_project"),
                new("Status", "open"),
                new("Description", "Verifying SQLite ON DELETE CASCADE across child tables."),
                new("Roles[0].Title", "Cascade Role"),
                new("Roles[0].SlotCount", "1"),
                new("Roles[0].SelectedSkillIds[0]", csharpId.ToString(CultureInfo.InvariantCulture)),
            ]);

        int postId;
        int roleId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            postId = await db.ProjectPosts.Where(p => p.Title == title).Select(p => p.Id).SingleAsync();
            roleId = await db.OpenRoles.Where(r => r.ProjectPostId == postId).Select(r => r.Id).SingleAsync();
        }

        using HttpClient applicantClient = TestHttpHelpers.CreateCookieClient(_factory);
        await TestHttpHelpers.SignInAsSeededUserAsync(applicantClient, "rinaltra");

        await TestHttpHelpers.PostFormAsync(
            applicantClient,
            $"/Posts/ToggleBookmark/{postId}",
            $"/Posts/Details/{postId}",
            []);

        await TestHttpHelpers.PostFormAsync(
            applicantClient,
            "/Posts/Apply",
            $"/Posts/Details/{postId}",
            [
                new("ProjectPostId", postId.ToString(CultureInfo.InvariantCulture)),
                new("OpenRoleId", roleId.ToString(CultureInfo.InvariantCulture)),
                new("Message", "Applying before owner deletes the post to verify cascade."),
            ]);

        HttpResponseMessage deleteResponse = await TestHttpHelpers.PostFormAsync(
            ownerClient,
            $"/Posts/Delete/{postId}",
            $"/Posts/Details/{postId}",
            []);
        Assert.Equal(HttpStatusCode.Redirect, deleteResponse.StatusCode);

        using IServiceScope verifyScope = _factory.Services.CreateScope();
        AppDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await verifyDb.ProjectPosts.AnyAsync(p => p.Id == postId));
        Assert.False(await verifyDb.OpenRoles.AnyAsync(r => r.Id == roleId));
        Assert.False(await verifyDb.RoleSkills.AnyAsync(rs => rs.OpenRoleId == roleId));
        Assert.False(await verifyDb.JoinRequests.AnyAsync(jr => jr.OpenRoleId == roleId));
        Assert.False(await verifyDb.Bookmarks.AnyAsync(b => b.ProjectPostId == postId));
    }
}
