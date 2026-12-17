using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TeamUp.Web.Services;

namespace TeamUp.Web.Controllers;

/// <summary>
/// Base controller providing shared current-user navigation state and toast helpers.
/// </summary>
public abstract class TeamUpControllerBase(ITeamUpQueryService queryService) : Controller
{
    protected ITeamUpQueryService QueryService { get; } = queryService;

    protected int? CurrentUserId => ResolveCurrentUserId();

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        ViewData["CurrentUser"] = await QueryService.GetCurrentUserNavAsync(
            CurrentUserId,
            context.HttpContext.RequestAborted);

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
}
