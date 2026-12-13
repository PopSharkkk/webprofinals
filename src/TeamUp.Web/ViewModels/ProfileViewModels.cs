using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace TeamUp.Web.ViewModels;

/// <summary>
/// Skill catalog item aligned with the skills table.
/// </summary>
public sealed record SkillOptionViewModel(
    int Id,
    string Name,
    string Category,
    string CategoryLabel);

/// <summary>
/// Student skill entry with proficiency aligned with the student_skills table.
/// </summary>
public sealed record StudentSkillViewModel(
    int SkillId,
    string SkillName,
    string Category,
    string CategoryLabel,
    string Proficiency);

/// <summary>
/// Grouped student skills for rendering the Skills Matrix by category.
/// </summary>
public sealed record SkillCategoryGroupViewModel(
    string Category,
    string CategoryLabel,
    IReadOnlyList<StudentSkillViewModel> Skills);

/// <summary>
/// View contract for the Student Profile page (/Profile).
/// </summary>
public sealed record ProfileViewModel(
    int UserId,
    string Username,
    string Email,
    string FullName,
    string Initials,
    string? Nrp,
    string? Major,
    int? BatchYear,
    string? Bio,
    [property: SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "View model URL rendered in Razor templates.")]
    string? GitHubUrl,
    [property: SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "View model URL rendered in Razor templates.")]
    string? PortfolioUrl,
    bool IsOpenToTeam,
    bool IsOwnProfile,
    DateTimeOffset CreatedAt,
    IReadOnlyList<StudentSkillViewModel> Skills,
    IReadOnlyList<SkillCategoryGroupViewModel> SkillGroups,
    int OwnedSquadsCount,
    int ActiveApplicationsCount);

/// <summary>
/// Selectable skill row bound in the Edit Profile form.
/// </summary>
public sealed class StudentSkillInputModel
{
    public int SkillId { get; set; }

    public string SkillName { get; set; } = string.Empty;

    public string Category { get; set; } = "other";

    public string CategoryLabel { get; set; } = "Other";

    public bool IsSelected { get; set; }

    public string Proficiency { get; set; } = "intermediate";
}

/// <summary>
/// Form contract for editing the signed-in student's profile and skills (/Profile/Edit).
/// </summary>
public sealed class EditProfileViewModel
{
    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Full name must be between 2 and 100 characters.")]
    public string FullName { get; set; } = string.Empty;

    [StringLength(20, ErrorMessage = "NRP must be at most 20 characters.")]
    public string? Nrp { get; set; }

    [StringLength(80, ErrorMessage = "Major must be at most 80 characters.")]
    public string? Major { get; set; }

    [Range(2000, 2100, ErrorMessage = "Batch year must be between 2000 and 2100.")]
    public int? BatchYear { get; set; }

    [StringLength(600, ErrorMessage = "Bio must be at most 600 characters.")]
    public string? Bio { get; set; }

    [Url(ErrorMessage = "Enter a valid GitHub URL starting with https://")]
    [StringLength(200, ErrorMessage = "GitHub URL must be at most 200 characters.")]
    [SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "Form-bound view model string URL.")]
    public string? GitHubUrl { get; set; }

    [Url(ErrorMessage = "Enter a valid portfolio URL starting with https://")]
    [StringLength(200, ErrorMessage = "Portfolio URL must be at most 200 characters.")]
    [SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "Form-bound view model string URL.")]
    public string? PortfolioUrl { get; set; }

    public bool IsOpenToTeam { get; set; } = true;

    public Collection<StudentSkillInputModel> Skills { get; } = [];

    public IReadOnlyList<SkillOptionViewModel> AvailableSkills { get; set; } = [];
}
