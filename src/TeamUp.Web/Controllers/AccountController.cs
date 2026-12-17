using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TeamUp.Web.Data;
using TeamUp.Web.Domain;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace TeamUp.Web.Controllers;

public sealed class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    AppDbContext db,
    ITeamUpQueryService queryService) : TeamUpControllerBase(queryService)
{
    [HttpGet("/Account/Login")]
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocalOrAction(returnUrl, nameof(DashboardController.Index), "Dashboard");
        }

        LoginViewModel model = new()
        {
            ReturnUrl = returnUrl,
        };

        return View(model);
    }

    [HttpPost("/Account/Login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        string identifier = model.EmailOrUsername.Trim();
        ApplicationUser? user = await userManager.FindByNameAsync(identifier)
            ?? await userManager.FindByEmailAsync(identifier);

        if (user is null)
        {
            model.ErrorMessage = "Invalid email/username or password.";
            ModelState.AddModelError(string.Empty, model.ErrorMessage);
            return View(model);
        }

        SignInResult signInResult = await signInManager.PasswordSignInAsync(
            user,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (signInResult.IsLockedOut)
        {
            model.ErrorMessage = "Too many failed attempts. Please wait a minute and try again.";
            ModelState.AddModelError(string.Empty, model.ErrorMessage);
            return View(model);
        }

        if (!signInResult.Succeeded)
        {
            model.ErrorMessage = "Invalid email/username or password.";
            ModelState.AddModelError(string.Empty, model.ErrorMessage);
            return View(model);
        }

        DateTime now = DateTime.UtcNow;
        user.LastLoginAt = now;
        user.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        string displayName = await db.StudentProfiles
            .AsNoTracking()
            .Where(p => p.UserId == user.Id)
            .Select(p => p.FullName)
            .FirstOrDefaultAsync(cancellationToken) ?? user.UserName ?? "Student";

        SetToastSuccess($"Welcome back, {displayName}.");
        return RedirectToLocalOrAction(model.ReturnUrl, nameof(DashboardController.Index), "Dashboard");
    }

    [HttpGet("/Account/Register")]
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    public IActionResult Register(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocalOrAction(returnUrl, nameof(DashboardController.Index), "Dashboard");
        }

        RegisterViewModel model = new()
        {
            ReturnUrl = returnUrl,
            BatchYear = 2025,
        };

        return View(model);
    }

    [HttpPost("/Account/Register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        string username = model.Username.Trim();
        string email = model.Email.Trim();
        string? nrp = NormalizeOptionalText(model.Nrp);

        if (await userManager.FindByNameAsync(username) is not null)
        {
            ModelState.AddModelError(nameof(model.Username), "That username is already taken.");
            return View(model);
        }

        if (await userManager.FindByEmailAsync(email) is not null)
        {
            ModelState.AddModelError(nameof(model.Email), "That email address is already registered.");
            return View(model);
        }

        if (nrp is not null && await db.StudentProfiles.AsNoTracking().AnyAsync(p => p.Nrp == nrp, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.Nrp), "That NRP is already registered to another student profile.");
            return View(model);
        }

        DateTime now = DateTime.UtcNow;
        ApplicationUser user = new()
        {
            UserName = username,
            Email = email,
            EmailConfirmed = true,
            LastLoginAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        IdentityResult createResult = await userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            foreach (IdentityError error in createResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        StudentProfile profile = new()
        {
            UserId = user.Id,
            FullName = model.FullName.Trim(),
            Nrp = nrp,
            Major = NormalizeOptionalText(model.Major),
            BatchYear = model.BatchYear,
            IsOpenToTeam = true,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.StudentProfiles.Add(profile);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        await signInManager.SignInAsync(user, isPersistent: true);
        SetToastSuccess($"Account created. Welcome to TeamUp, {profile.FullName}.");

        return RedirectToLocalOrAction(model.ReturnUrl, nameof(DashboardController.Index), "Dashboard");
    }

    [HttpPost("/Account/Logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        SetToastInfo("You have been signed out.");
        return RedirectToAction(nameof(HomeController.Index), "Home");
    }

    [HttpPost("/Account/DemoLogin")]
    [ValidateAntiForgeryToken]
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "ASP.NET Core MVC local redirect URL parameter.")]
    public async Task<IActionResult> DemoLogin(string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        ApplicationUser? demoUser = await userManager.FindByNameAsync("rinaltra");
        if (demoUser is null)
        {
            SetToastError("Demo account is not available.");
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        DateTime now = DateTime.UtcNow;
        demoUser.LastLoginAt = now;
        demoUser.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        await signInManager.SignInAsync(demoUser, isPersistent: true);
        SetToastSuccess("Signed in as Demo Student (Rinaltra Nabasa Simanungkalit).");

        return RedirectToLocalOrAction(returnUrl, nameof(DashboardController.Index), "Dashboard");
    }

    private static string? NormalizeOptionalText(string? value)
    {
        string? trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }
}
