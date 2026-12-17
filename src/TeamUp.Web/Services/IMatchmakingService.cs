using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Services;

/// <summary>
/// Write service for bookmarks and join request workflows.
/// </summary>
public interface IMatchmakingService
{
    Task<ServiceResult> ToggleBookmarkAsync(int postId, int userId, CancellationToken cancellationToken = default);

    Task<ServiceResult> SubmitJoinRequestAsync(int applicantId, JoinRequestInputModel input, CancellationToken cancellationToken = default);

    Task<ServiceResult> ReviewJoinRequestAsync(int requestId, int reviewerUserId, bool accept, CancellationToken cancellationToken = default);

    Task<ServiceResult> WithdrawJoinRequestAsync(int requestId, int applicantUserId, CancellationToken cancellationToken = default);
}
