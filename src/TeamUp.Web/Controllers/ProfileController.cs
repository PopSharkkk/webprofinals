using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

public sealed class ProfileController(
    ITeamUpQueryService queryService,
    IProfileService profileService) : TeamUpControllerBase(queryService)
{
    [HttpGet("/Profile")]
    [HttpGet("/Profile/{id:int}")]
    public async Task<IActionResult> Index(int? id = null, CancellationToken cancellationToken = default)
    {
        int? targetUserId = id ?? CurrentUserId;
        if (targetUserId is null)
        {
            return Challenge();
        }

        ProfileViewModel? model = await QueryService.GetProfileAsync(targetUserId.Value, CurrentUserId, cancellationToken);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [Authorize]
    [HttpGet("/Profile/Edit")]
    public async Task<IActionResult> Edit(CancellationToken cancellationToken)
    {
        if (CurrentUserId is null)
        {
            return Challenge();
        }

        EditProfileViewModel? model = await QueryService.BuildEditProfileFormAsync(CurrentUserId.Value, cancellationToken);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [Authorize]
    [HttpPost("/Profile/Edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditProfileViewModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (CurrentUserId is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            await QueryService.PopulateEditProfileOptionsAsync(model, cancellationToken);
            return View(model);
        }

        ServiceResult result = await profileService.UpdateProfileAsync(CurrentUserId.Value, model, cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await QueryService.PopulateEditProfileOptionsAsync(model, cancellationToken);
            return View(model);
        }

        SetToastSuccess(result.Message);
        return RedirectToAction(nameof(Index));
    }
}
