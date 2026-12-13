namespace TeamUp.Web.ViewModels;

/// <summary>
/// Summary counters displayed on the landing page.
/// </summary>
public sealed record HomeStatsViewModel(
    int ActiveSquadsCount,
    int OpenRolesCount,
    int StudentsReadyCount,
    int CompetitionsCount);

/// <summary>
/// View contract for the landing page.
/// Keeps Title, Subtitle, and SampleTags backwards-compatible for integration smoke tests.
/// </summary>
public sealed record HomeViewModel(
    string Title,
    string Subtitle,
    IReadOnlyList<string> SampleTags,
    HomeStatsViewModel Stats,
    PostCardViewModel? SpotlightSquad,
    IReadOnlyList<PostCardViewModel> FeaturedPosts,
    IReadOnlyList<string> CompetitionTracks);
