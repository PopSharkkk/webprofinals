using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using TeamUp.Web.Data;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

/// <summary>
/// Base controller providing shared current-user navigation state and toast helpers.
/// </summary>
public abstract class TeamUpControllerBase : Controller
{
    private readonly AppDbContext? _db;
    private readonly FrontendMockDataService? _mockData;

    protected TeamUpControllerBase(AppDbContext db)
    {
        _db = db;
    }

    protected TeamUpControllerBase(FrontendMockDataService mockData, AppDbContext? db = null)
    {
        _mockData = mockData;
        _db = db;
    }

    protected FrontendMockDataService MockData =>
        _mockData ?? throw new InvalidOperationException("Mock service is not configured for this controller.");

    protected AppDbContext Db =>
        _db ?? throw new InvalidOperationException("Database context is not configured for this controller.");

    protected int? CurrentUserId => ResolveCurrentUserId();

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        ViewData["CurrentUser"] = await BuildCurrentUserNavAsync(context.HttpContext.RequestAborted);

        await next();
    }

    protected void SetToastSuccess(string message)
    {
        TempData["ToastSuccess"] = message;
    }

    protected void SetToastError(string message)
    {
        TempData["ToastError"] = message;
    }

    protected void SetToastInfo(string message)
    {
        TempData["ToastInfo"] = message;
    }

    protected IActionResult RedirectToLogin(string? infoMessage = null)
    {
        if (!string.IsNullOrWhiteSpace(infoMessage))
        {
            SetToastInfo(infoMessage);
        }

        string returnUrl = $"{Request.Path}{Request.QueryString}";
        return RedirectToAction("Login", "Account", new { returnUrl });
    }

    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    protected IActionResult RedirectToLocalOrAction(
        string? returnUrl,
        string actionName,
        string controllerName,
        object? routeValues = null)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction(actionName, controllerName, routeValues);
    }

    private int? ResolveCurrentUserId()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        string? rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(rawId, out int userId) ? userId : null;
    }

    private async Task<CurrentUserNavViewModel> BuildCurrentUserNavAsync(CancellationToken cancellationToken)
    {
        int? userId = CurrentUserId;
        if (userId is null)
        {
            return CurrentUserNavViewModel.Anonymous;
        }

        if (_db is null)
        {
            return CurrentUserNavViewModel.Anonymous;
        }

        var account = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId.Value)
            .Select(u => new
            {
                u.Id,
                u.UserName,
                FullName = u.StudentProfile != null ? u.StudentProfile.FullName : (u.UserName ?? "Student"),
                Nrp = u.StudentProfile != null ? u.StudentProfile.Nrp : null,
                IsOpenToTeam = u.StudentProfile != null && u.StudentProfile.IsOpenToTeam,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (account is null)
        {
            return CurrentUserNavViewModel.Anonymous;
        }

        int pendingIncomingCount = await _db.JoinRequests
            .AsNoTracking()
            .CountAsync(
                jr => jr.Status == "pending"
                    && jr.OpenRole != null
                    && jr.OpenRole.ProjectPost != null
                    && jr.OpenRole.ProjectPost.OwnerId == account.Id,
                cancellationToken);

        return new CurrentUserNavViewModel(
            IsAuthenticated: true,
            UserId: account.Id,
            FullName: account.FullName,
            Username: account.UserName ?? string.Empty,
            Initials: BuildInitials(account.FullName),
            Nrp: account.Nrp,
            PendingIncomingCount: pendingIncomingCount,
            IsOpenToTeam: account.IsOpenToTeam);
    }

    private static string BuildInitials(string fullName)
    {
        string[] parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => "ST",
            1 => parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant(),
            _ => string.Concat(parts[0][0], parts[^1][0]).ToUpperInvariant(),
        };
    }
}
