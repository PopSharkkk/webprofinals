using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

/// <summary>
/// Base controller providing shared current-user navigation state, demo cookie helpers, and toast helpers.
/// TODO(Backend): Replace demo cookie user resolution with ASP.NET Core Identity ClaimsPrincipal + UserManager.
/// </summary>
public abstract class TeamUpControllerBase(FrontendMockDataService mockData) : Controller
{
    protected FrontendMockDataService MockData { get; } = mockData;

    protected int? CurrentUserId => ResolveCurrentUserId();

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        CurrentUserNavViewModel navUser = MockData.GetCurrentUserNav(CurrentUserId);
        ViewData["CurrentUser"] = navUser;

        base.OnActionExecuting(context);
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

    protected void SignInDemoUser(int userId, bool rememberMe)
    {
        CookieOptions options = new()
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Expires = rememberMe ? DateTimeOffset.UtcNow.AddDays(14) : null,
        };

        Response.Cookies.Append(
            FrontendMockDataService.DemoAuthCookieName,
            userId.ToString(CultureInfo.InvariantCulture),
            options);
    }

    protected void SignOutDemoUser()
    {
        Response.Cookies.Delete(FrontendMockDataService.DemoAuthCookieName);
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
        if (!Request.Cookies.TryGetValue(FrontendMockDataService.DemoAuthCookieName, out string? rawValue))
        {
            return null;
        }

        if (!int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedUserId))
        {
            return null;
        }

        return MockData.UserExists(parsedUserId) ? parsedUserId : null;
    }
}
