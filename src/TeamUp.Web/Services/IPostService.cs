using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Services;

/// <summary>
/// Transactional write service for competition/project posts and open roles.
/// </summary>
public interface IPostService
{
    Task<ServiceResult> CreatePostAsync(int ownerId, PostFormViewModel form, CancellationToken cancellationToken = default);

    Task<ServiceResult> UpdatePostAsync(int postId, int ownerId, PostFormViewModel form, CancellationToken cancellationToken = default);

    Task<ServiceResult> DeletePostAsync(int postId, int ownerId, CancellationToken cancellationToken = default);

    Task<ServiceResult> AddRoleAsync(int postId, int ownerId, OpenRoleInputModel input, CancellationToken cancellationToken = default);

    Task<(ServiceResult Result, int? ProjectPostId)> DeleteRoleAsync(int roleId, int ownerId, CancellationToken cancellationToken = default);
}
