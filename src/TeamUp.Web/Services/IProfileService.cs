using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Services;

/// <summary>
/// Write service for student profiles and skill proficiency updates.
/// </summary>
public interface IProfileService
{
    Task<ServiceResult> UpdateProfileAsync(int currentUserId, EditProfileViewModel form, CancellationToken cancellationToken = default);
}
