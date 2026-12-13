using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

public sealed class PostsController(FrontendMockDataService mockData) : TeamUpControllerBase(mockData)
{
    // TODO(Backend): Replace with EF Core query service supporting search, category, skill, status filters, and pagination.
    [HttpGet("/Posts")]
    public IActionResult Index(
        [FromQuery(Name = "q")] string? searchQuery,
        [FromQuery] string? category,
        [FromQuery] string? skill,
        [FromQuery] string? status,
        [FromQuery] int page = 1)
    {
        PostListViewModel model = MockData.GetPostList(
            CurrentUserId,
            searchQuery,
            category,
            skill,
            status,
            page,
            FrontendMockDataService.DefaultPageSize);

        return View(model);
    }

    // TODO(Backend): Replace with EF Core post detail query including roles and owner profile.
    [HttpGet("/Posts/Details/{id:int}")]
    public IActionResult Details(int id)
    {
        PostDetailViewModel? model = MockData.GetPostDetail(id, CurrentUserId);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    // TODO(Backend): Protect with [Authorize] once ASP.NET Core Identity auth replaces demo cookie session.
    [HttpGet("/Posts/Create")]
    public IActionResult Create()
    {
        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in or use Quick Demo Sign-In to post a new squad.");
        }

        PostFormViewModel model = MockData.BuildEmptyPostForm();
        return View(model);
    }

    // TODO(Backend): Replace with EF Core transactional create on project_posts, open_roles, and role_skills.
    [HttpPost("/Posts/Create")]
    [ValidateAntiForgeryToken]
    public IActionResult Create(PostFormViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in to publish a squad.");
        }

        if (!ModelState.IsValid)
        {
            MockData.PopulatePostFormOptions(model);
            return View(model);
        }

        ServiceResult result = MockData.CreatePost(CurrentUserId.Value, model);
        if (!result.Succeeded || result.CreatedId is null)
        {
            SetToastError(result.Message);
            MockData.PopulatePostFormOptions(model);
            return View(model);
        }

        SetToastSuccess(result.Message);
        return RedirectToAction(nameof(Details), new { id = result.CreatedId.Value });
    }

    // TODO(Backend): Replace with EF Core owner-verified edit load.
    [HttpGet("/Posts/Edit/{id:int}")]
    public IActionResult Edit(int id)
    {
        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in to edit your squad.");
        }

        PostFormViewModel? model = MockData.BuildEditPostForm(id, CurrentUserId.Value);
        if (model is null)
        {
            SetToastError("You can only edit squads that you lead.");
            return RedirectToAction(nameof(Details), new { id });
        }

        return View(model);
    }

    // TODO(Backend): Replace with EF Core owner-verified update.
    [HttpPost("/Posts/Edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(int id, PostFormViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in to update your squad.");
        }

        model.Id = id;
        if (!ModelState.IsValid)
        {
            MockData.PopulatePostFormOptions(model);
            return View(model);
        }

        ServiceResult result = MockData.UpdatePost(id, CurrentUserId.Value, model);
        if (!result.Succeeded)
        {
            SetToastError(result.Message);
            MockData.PopulatePostFormOptions(model);
            return View(model);
        }

        SetToastSuccess(result.Message);
        return RedirectToAction(nameof(Details), new { id });
    }

    // TODO(Backend): Replace with EF Core owner-verified delete on project_posts.
    [HttpPost("/Posts/Delete/{id:int}")]
    [ValidateAntiForgeryToken]
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    public IActionResult Delete(int id, string? returnUrl = null)
    {
        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in to manage your squads.");
        }

        ServiceResult result = MockData.DeletePost(id, CurrentUserId.Value);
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

    // TODO(Backend): Replace with EF Core bookmarks toggle service.
    [HttpPost("/Posts/ToggleBookmark/{id:int}")]
    [ValidateAntiForgeryToken]
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    public IActionResult ToggleBookmark(int id, string? returnUrl = null)
    {
        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in or use Quick Demo Sign-In to save squads to your bookmarks.");
        }

        ServiceResult result = MockData.ToggleBookmark(id, CurrentUserId.Value);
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

    // TODO(Backend): Replace with EF Core join_requests insert honoring ux_join_requests_active.
    [HttpPost("/Posts/Apply")]
    [ValidateAntiForgeryToken]
    public IActionResult Apply(JoinRequestInputModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in or use Quick Demo Sign-In to apply to an open role.");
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

        ServiceResult result = MockData.SubmitJoinRequest(CurrentUserId.Value, model);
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

    // TODO(Backend): Replace with EF Core owner-verified insert on open_roles + role_skills.
    [HttpPost("/Posts/AddRole/{postId:int}")]
    [ValidateAntiForgeryToken]
    public IActionResult AddRole(int postId, OpenRoleInputModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in to manage squad roles.");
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

        ServiceResult result = MockData.AddRole(postId, CurrentUserId.Value, model);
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

    // TODO(Backend): Replace with EF Core owner-verified delete on open_roles.
    [HttpPost("/Posts/DeleteRole/{roleId:int}")]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteRole(int roleId)
    {
        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in to manage squad roles.");
        }

        (ServiceResult result, int? postId) = MockData.DeleteRole(roleId, CurrentUserId.Value);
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
