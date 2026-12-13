using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

public sealed class AccountController(FrontendMockDataService mockData) : TeamUpControllerBase(mockData)
{
    [HttpGet("/Account/Login")]
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    public IActionResult Login(string? returnUrl = null)
    {
        LoginViewModel model = new()
        {
            ReturnUrl = returnUrl,
        };

        return View(model);
    }

    // TODO(Backend): Replace with ASP.NET Core Identity SignInManager.PasswordSignInAsync.
    [HttpPost("/Account/Login")]
    [ValidateAntiForgeryToken]
    public IActionResult Login(LoginViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        (ServiceResult result, int? userId) = MockData.Authenticate(model.EmailOrUsername, model.Password);
        if (!result.Succeeded || userId is null)
        {
            model.ErrorMessage = result.Message;
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }

        SignInDemoUser(userId.Value, model.RememberMe);
        SetToastSuccess(result.Message);

        return RedirectToLocalOrAction(model.ReturnUrl, nameof(DashboardController.Index), "Dashboard");
    }

    [HttpGet("/Account/Register")]
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    public IActionResult Register(string? returnUrl = null)
    {
        RegisterViewModel model = new()
        {
            ReturnUrl = returnUrl,
            BatchYear = 2025,
        };

        return View(model);
    }

    // TODO(Backend): Replace with ASP.NET Core Identity UserManager.CreateAsync + student_profiles creation.
    [HttpPost("/Account/Register")]
    [ValidateAntiForgeryToken]
    public IActionResult Register(RegisterViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        (ServiceResult result, int? userId) = MockData.Register(model);
        if (!result.Succeeded || userId is null)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }

        SignInDemoUser(userId.Value, rememberMe: true);
        SetToastSuccess(result.Message);

        return RedirectToLocalOrAction(model.ReturnUrl, nameof(DashboardController.Index), "Dashboard");
    }

    // TODO(Backend): Replace with ASP.NET Core Identity SignInManager.SignOutAsync.
    [HttpPost("/Account/Logout")]
    [ValidateAntiForgeryToken]
    public IActionResult Logout()
    {
        SignOutDemoUser();
        SetToastInfo("You have been signed out.");
        return RedirectToAction(nameof(HomeController.Index), "Home");
    }

    // TODO(Backend): Remove or gate to Development environment once real Identity seeding is complete.
    [HttpPost("/Account/DemoLogin")]
    [ValidateAntiForgeryToken]
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    public IActionResult DemoLogin(string? returnUrl = null)
    {
        SignInDemoUser(FrontendMockDataService.DefaultDemoUserId, rememberMe: true);
        SetToastSuccess("Signed in as Demo Student (Rinaltra Nabasa Simanungkalit).");

        return RedirectToLocalOrAction(returnUrl, nameof(DashboardController.Index), "Dashboard");
    }
}
