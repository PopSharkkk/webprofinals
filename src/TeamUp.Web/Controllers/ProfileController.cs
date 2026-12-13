using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

public sealed class ProfileController(FrontendMockDataService mockData) : TeamUpControllerBase(mockData)
{
    // TODO(Backend): Replace with EF Core student_profiles + student_skills query.
    [HttpGet("/Profile")]
    [HttpGet("/Profile/{id:int}")]
    public IActionResult Index(int? id = null)
    {
        int? targetUserId = id ?? CurrentUserId;
        if (targetUserId is null)
        {
            return RedirectToLogin("Sign in or use Quick Demo Sign-In to view your student profile.");
        }

        ProfileViewModel? model = MockData.GetProfile(targetUserId.Value, CurrentUserId);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    // TODO(Backend): Protect with [Authorize] and load editable student_profiles from EF Core.
    [HttpGet("/Profile/Edit")]
    public IActionResult Edit()
    {
        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in or use Quick Demo Sign-In to edit your student profile.");
        }

        EditProfileViewModel? model = MockData.BuildEditProfileForm(CurrentUserId.Value);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    // TODO(Backend): Replace with EF Core update on student_profiles and student_skills.
    [HttpPost("/Profile/Edit")]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(EditProfileViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in to save profile changes.");
        }

        if (!ModelState.IsValid)
        {
            MockData.PopulateEditProfileOptions(model);
            return View(model);
        }

        ServiceResult result = MockData.UpdateProfile(CurrentUserId.Value, model);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            MockData.PopulateEditProfileOptions(model);
            return View(model);
        }

        SetToastSuccess(result.Message);
        return RedirectToAction(nameof(Index));
    }
}
