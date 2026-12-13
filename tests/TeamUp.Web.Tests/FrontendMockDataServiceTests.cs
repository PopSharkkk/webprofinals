using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;
using Xunit;

namespace TeamUp.Web.Tests;

public sealed class FrontendMockDataServiceTests
{
    [Fact]
    public void SeedCatalog_ContainsExactly100UniquePostsWithExpectedStatusAndCategoryMix()
    {
        FrontendMockDataService service = new();

        PostListViewModel allPage1 = service.GetPostList(null, null, null, null, "all", page: 1, pageSize: 48);
        PostListViewModel allPage2 = service.GetPostList(null, null, null, null, "all", page: 2, pageSize: 48);
        PostListViewModel allPage3 = service.GetPostList(null, null, null, null, "all", page: 3, pageSize: 48);

        List<PostCardViewModel> allPosts =
        [
            .. allPage1.Posts,
            .. allPage2.Posts,
            .. allPage3.Posts,
        ];

        PostListViewModel openList = service.GetPostList(null, null, null, null, "open", page: 1, pageSize: 12);
        PostListViewModel closedList = service.GetPostList(null, null, null, null, "closed", page: 1, pageSize: 12);
        PostListViewModel archivedList = service.GetPostList(null, null, null, null, "archived", page: 1, pageSize: 12);

        Assert.Equal(100, allPage1.TotalMatchingCount);
        Assert.Equal(100, allPosts.Count);
        Assert.Equal(100, allPosts.Select(p => p.Title).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(allPosts, post => Assert.NotEmpty(post.OpenRoles));

        Assert.Equal(88, openList.TotalMatchingCount);
        Assert.Equal(8, closedList.TotalMatchingCount);
        Assert.Equal(4, archivedList.TotalMatchingCount);

        string[] expectedCategories = ["hackathon", "gemastik", "pkm", "course_project", "other"];
        foreach (string category in expectedCategories)
        {
            Assert.Contains(allPosts, post => string.Equals(post.Category, category, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void GetPostList_PaginatesAndClampsOutOfRangePagesGracefully()
    {
        FrontendMockDataService service = new();

        PostListViewModel firstPage = service.GetPostList(null, null, null, null, "open", page: 1, pageSize: 12);
        Assert.Equal(1, firstPage.Page);
        Assert.Equal(12, firstPage.PageSize);
        Assert.Equal(8, firstPage.TotalPages);
        Assert.Equal(1, firstPage.ShowingFrom);
        Assert.Equal(12, firstPage.ShowingTo);
        Assert.False(firstPage.HasPreviousPage);
        Assert.True(firstPage.HasNextPage);
        Assert.Equal(12, firstPage.Posts.Count);

        PostListViewModel clampedHigh = service.GetPostList(null, null, null, null, "open", page: 99, pageSize: 12);
        Assert.Equal(8, clampedHigh.Page);
        Assert.Equal(85, clampedHigh.ShowingFrom);
        Assert.Equal(88, clampedHigh.ShowingTo);
        Assert.Equal(4, clampedHigh.Posts.Count);
        Assert.True(clampedHigh.HasPreviousPage);
        Assert.False(clampedHigh.HasNextPage);

        PostListViewModel clampedLow = service.GetPostList(null, null, null, null, "open", page: -3, pageSize: 12);
        Assert.Equal(1, clampedLow.Page);
        Assert.Equal(1, clampedLow.ShowingFrom);
        Assert.Equal(12, clampedLow.ShowingTo);

        PostListViewModel empty = service.GetPostList(null, "zzznomatch999", null, null, "open", page: 2, pageSize: 12);
        Assert.Equal(0, empty.TotalMatchingCount);
        Assert.Equal(1, empty.Page);
        Assert.Equal(1, empty.TotalPages);
        Assert.Equal(0, empty.ShowingFrom);
        Assert.Equal(0, empty.ShowingTo);
        Assert.False(empty.HasPreviousPage);
        Assert.False(empty.HasNextPage);
    }

    [Fact]
    public void HomeStatsAndDemoDashboard_RemainConsistentWith100SeededPosts()
    {
        FrontendMockDataService service = new();

        HomeViewModel home = service.GetHomeViewModel(FrontendMockDataService.DefaultDemoUserId);
        Assert.Equal("TeamUp", home.Title);
        Assert.Contains("C#", home.SampleTags);
        Assert.Equal(88, home.Stats.ActiveSquadsCount);
        Assert.True(home.Stats.OpenRolesCount > 150);
        Assert.True(home.Stats.StudentsReadyCount >= 15);
        Assert.NotNull(home.SpotlightSquad);
        Assert.Equal(1, home.SpotlightSquad.Id);

        DashboardViewModel dashboard = service.GetDashboard(FrontendMockDataService.DefaultDemoUserId, "squads");
        Assert.Equal(2, dashboard.MySquadsCount);
        Assert.Equal(3, dashboard.PendingIncomingCount);
        Assert.Equal(2, dashboard.ActiveApplicationsCount);
        Assert.Equal(2, dashboard.SavedBookmarksCount);
    }
}
