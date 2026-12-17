using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

public sealed class PostsController(
    ITeamUpQueryService queryService,
    IPostService postService,
    IMatchmakingService matchmakingService) : TeamUpControllerBase(queryService)
{
    [HttpGet("/Posts")]
    public async Task<IActionResult> Index(
        [FromQuery(Name = "q")] string? searchQuery,
        [FromQuery] string? category,
        [FromQuery] string? skill,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default)
    {
        PostListViewModel model = await QueryService.GetPostListAsync(
            CurrentUserId,
            searchQuery,
            category,
            skill,
            status,
            page,
            TeamUpFormatting.DefaultPageSize,
            cancellationToken);

        return View(model);
    }

    [HttpGet("/Posts/Details/{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        PostDetailViewModel? model = await QueryService.GetPostDetailAsync(id, CurrentUserId, cancellationToken);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [Authorize]
    [HttpGet("/Posts/Create")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        PostFormViewModel model = await QueryService.BuildEmptyPostFormAsync(cancellationToken);
        return View(model);
    }

    [Authorize]
    [HttpPost("/Posts/Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PostFormViewModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (CurrentUserId is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            await QueryService.PopulatePostFormOptionsAsync(model, cancellationToken);
            return View(model);
        }

        ServiceResult result = await postService.CreatePostAsync(CurrentUserId.Value, model, cancellationToken);
        if (!result.Succeeded || result.CreatedId is null)
        {
            SetToastError(result.Message);
            await QueryService.PopulatePostFormOptionsAsync(model, cancellationToken);
            return View(model);
        }

        SetToastSuccess(result.Message);
        return RedirectToAction(nameof(Details), new { id = result.CreatedId.Value });
    }

    [Authorize]
    [HttpGet("/Posts/Edit/{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        if (CurrentUserId is null)
        {
            return Challenge();
        }

        PostFormViewModel? model = await QueryService.BuildEditPostFormAsync(id, CurrentUserId.Value, cancellationToken);
        if (model is null)
        {
            SetToastError("You can only edit squads that you lead.");
            return RedirectToAction(nameof(Details), new { id });
        }

        return View(model);
    }

    [Authorize]
    [HttpPost("/Posts/Edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PostFormViewModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (CurrentUserId is null)
        {
            return Challenge();
        }

        model.Id = id;
        if (!ModelState.IsValid)
        {
            await QueryService.PopulatePostFormOptionsAsync(model, cancellationToken);
            return View(model);
        }

        ServiceResult result = await postService.UpdatePostAsync(id, CurrentUserId.Value, model, cancellationToken);
        if (!result.Succeeded)
        {
            SetToastError(result.Message);
            await QueryService.PopulatePostFormOptionsAsync(model, cancellationToken);
            return View(model);
        }

        SetToastSuccess(result.Message);
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize]
    [HttpPost("/Posts/Delete/{id:int}")]
    [ValidateAntiForgeryToken]
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    public async Task<IActionResult> Delete(int id, string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        if (CurrentUserId is null)
        {
            return Challenge();
        }

        ServiceResult result = await postService.DeletePostAsync(id, CurrentUserId.Value, cancellationToken);
        if (result.Succeeded)
        {
            SetToastSuccess(result.Message);
        }
        else
        {
            SetToastError(result.Message);
        }

        return RedirectToLocalOrAction(returnUrl, nameof(DashboardController.Index), "Dashboard", new { tab = "squads" });
    }

    [Authorize]
    [HttpPost("/Posts/ToggleBookmark/{id:int}")]
    [ValidateAntiForgeryToken]
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    public async Task<IActionResult> ToggleBookmark(int id, string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        if (CurrentUserId is null)
        {
            return Challenge();
        }

        ServiceResult result = await matchmakingService.ToggleBookmarkAsync(id, CurrentUserId.Value, cancellationToken);
        if (result.Succeeded)
        {
            SetToastSuccess(result.Message);
        }
        else
        {
            SetToastError(result.Message);
        }

        return RedirectToLocalOrAction(returnUrl, nameof(Details), "Posts", new { id });
    }

    [Authorize]
    [HttpPost("/Posts/Apply")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(JoinRequestInputModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (CurrentUserId is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            string firstError = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                ?? "Please fill in your pitch before submitting.";

            SetToastError(firstError);
            return RedirectToAction(nameof(Details), new { id = model.ProjectPostId });
        }

        ServiceResult result = await matchmakingService.SubmitJoinRequestAsync(CurrentUserId.Value, model, cancellationToken);
        if (result.Succeeded)
        {
            SetToastSuccess(result.Message);
        }
        else
        {
            SetToastError(result.Message);
        }

        return RedirectToAction(nameof(Details), new { id = model.ProjectPostId });
    }

    [Authorize]
    [HttpPost("/Posts/AddRole/{postId:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddRole(int postId, OpenRoleInputModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (CurrentUserId is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            string firstError = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                ?? "Please enter a valid role title and slot count.";

            SetToastError(firstError);
            return RedirectToAction(nameof(Details), new { id = postId });
        }

        ServiceResult result = await postService.AddRoleAsync(postId, CurrentUserId.Value, model, cancellationToken);
        if (result.Succeeded)
        {
            SetToastSuccess(result.Message);
        }
        else
        {
            SetToastError(result.Message);
        }

        return RedirectToAction(nameof(Details), new { id = postId });
    }

    [Authorize]
    [HttpPost("/Posts/DeleteRole/{roleId:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRole(int roleId, CancellationToken cancellationToken)
    {
        if (CurrentUserId is null)
        {
            return Challenge();
        }

        (ServiceResult result, int? postId) = await postService.DeleteRoleAsync(roleId, CurrentUserId.Value, cancellationToken);
        if (result.Succeeded)
        {
            SetToastSuccess(result.Message);
        }
        else
        {
            SetToastError(result.Message);
        }

        if (postId is not null)
        {
            return RedirectToAction(nameof(Details), new { id = postId.Value });
        }

        return RedirectToAction(nameof(DashboardController.Index), "Dashboard", new { tab = "squads" });
    }
}
