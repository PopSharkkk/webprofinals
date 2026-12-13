using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace TeamUp.Web.ViewModels;

/// <summary>
/// Form contract for student sign-in (/Account/Login).
/// </summary>
public sealed class LoginViewModel
{
    [Required(ErrorMessage = "Email or username is required.")]
    [StringLength(120)]
    public string EmailOrUsername { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }

    [SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "Relative local return URL bound by ASP.NET Core MVC.")]
    public string? ReturnUrl { get; set; }

    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Form contract for creating a new student account (/Account/Register).
/// </summary>
public sealed class RegisterViewModel
{
    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Full name must be between 2 and 100 characters.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Username is required.")]
    [StringLength(40, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 40 characters.")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [StringLength(20, ErrorMessage = "NRP must be at most 20 characters.")]
    public string? Nrp { get; set; }

    [StringLength(80, ErrorMessage = "Major must be at most 80 characters.")]
    public string? Major { get; set; }

    [Range(2000, 2100, ErrorMessage = "Batch year must be between 2000 and 2100.")]
    public int? BatchYear { get; set; }

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your password.")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;

    [SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "Relative local return URL bound by ASP.NET Core MVC.")]
    public string? ReturnUrl { get; set; }
}

/// <summary>
/// Lightweight signed-in user summary exposed via ViewData["CurrentUser"] for _Layout and _Navbar.
/// </summary>
public sealed record CurrentUserNavViewModel(
    bool IsAuthenticated,
    int? UserId,
    string FullName,
    string Username,
    string Initials,
    string? Nrp,
    int PendingIncomingCount,
    bool IsOpenToTeam)
{
    public static CurrentUserNavViewModel Anonymous { get; } = new(
        IsAuthenticated: false,
        UserId: null,
        FullName: string.Empty,
        Username: string.Empty,
        Initials: string.Empty,
        Nrp: null,
        PendingIncomingCount: 0,
        IsOpenToTeam: false);
}
