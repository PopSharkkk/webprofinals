namespace TeamUp.Web.ViewModels;

/// <summary>
/// View contract for the user's Workspace dashboard (/Dashboard).
/// </summary>
public sealed record DashboardViewModel(
    string ActiveTab,
    string UserFullName,
    int MySquadsCount,
    int PendingIncomingCount,
    int ActiveApplicationsCount,
    int SavedBookmarksCount,
    IReadOnlyList<MyPostSummaryViewModel> MyPosts,
    IReadOnlyList<IncomingRequestViewModel> IncomingRequests,
    IReadOnlyList<OutgoingRequestViewModel> OutgoingRequests,
    IReadOnlyList<BookmarkItemViewModel> Bookmarks);

/// <summary>
/// Summary row for a squad owned by the signed-in user.
/// </summary>
public sealed record MyPostSummaryViewModel(
    int Id,
    string Title,
    string Category,
    string CategoryLabel,
    string? EventName,
    string Status,
    DateOnly? DeadlineDate,
    string? DeadlineLabel,
    int OpenRolesCount,
    int FilledSlots,
    int TotalSlots,
    int PendingRequestsCount,
    DateTimeOffset CreatedAt);

/// <summary>
/// Incoming join request submitted by another student to one of the user's open roles.
/// </summary>
public sealed record IncomingRequestViewModel(
    int Id,
    int ProjectPostId,
    string PostTitle,
    int OpenRoleId,
    string RoleTitle,
    int ApplicantUserId,
    string ApplicantName,
    string ApplicantInitials,
    string? ApplicantNrp,
    string? ApplicantMajor,
    int? ApplicantBatchYear,
    IReadOnlyList<SkillBadgeViewModel> ApplicantSkills,
    string Message,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

/// <summary>
/// Outgoing join request submitted by the signed-in user to another student's squad.
/// </summary>
public sealed record OutgoingRequestViewModel(
    int Id,
    int ProjectPostId,
    string PostTitle,
    string PostCategory,
    string PostCategoryLabel,
    string? EventName,
    int OpenRoleId,
    string RoleTitle,
    string SquadOwnerName,
    string Message,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

/// <summary>
/// Bookmarked project post entry for the Saved Bookmarks tab.
/// </summary>
public sealed record BookmarkItemViewModel(
    int ProjectPostId,
    DateTimeOffset SavedAt,
    PostCardViewModel Post);
