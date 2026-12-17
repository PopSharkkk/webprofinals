using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Services;

/// <summary>
/// Read-only query service powering TeamUp pages and form option population.
/// </summary>
public interface ITeamUpQueryService
{
    Task<CurrentUserNavViewModel> GetCurrentUserNavAsync(int? currentUserId, CancellationToken cancellationToken = default);

    Task<HomeViewModel> GetHomeViewModelAsync(int? currentUserId, CancellationToken cancellationToken = default);

    Task<PostListViewModel> GetPostListAsync(
        int? currentUserId,
        string? searchQuery,
        string? category,
        string? skill,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PostDetailViewModel?> GetPostDetailAsync(int postId, int? currentUserId, CancellationToken cancellationToken = default);

    Task<DashboardViewModel> GetDashboardAsync(int currentUserId, string? activeTab, CancellationToken cancellationToken = default);

    Task<ProfileViewModel?> GetProfileAsync(int targetUserId, int? currentUserId, CancellationToken cancellationToken = default);

    Task<PostFormViewModel> BuildEmptyPostFormAsync(CancellationToken cancellationToken = default);

    Task<PostFormViewModel?> BuildEditPostFormAsync(int postId, int ownerId, CancellationToken cancellationToken = default);

    Task PopulatePostFormOptionsAsync(PostFormViewModel form, CancellationToken cancellationToken = default);

    Task<EditProfileViewModel?> BuildEditProfileFormAsync(int currentUserId, CancellationToken cancellationToken = default);

    Task PopulateEditProfileOptionsAsync(EditProfileViewModel form, CancellationToken cancellationToken = default);
}
