using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace TeamUp.Web.ViewModels;

/// <summary>
/// Reusable option item for filter pills and dropdown controls.
/// </summary>
public sealed record FilterOptionViewModel(
    string Value,
    string Label,
    int Count = 0);

/// <summary>
/// Display contract for a skill tag chip with optional student proficiency.
/// </summary>
public sealed record SkillBadgeViewModel(
    int SkillId,
    string Name,
    string Category,
    string? Proficiency = null);

/// <summary>
/// Display contract for an open role slot inside a project post.
/// </summary>
public sealed record OpenRoleViewModel(
    int Id,
    int ProjectPostId,
    string Title,
    string? Description,
    int SlotCount,
    int FilledSlots,
    string Status,
    IReadOnlyList<SkillBadgeViewModel> RequiredSkills,
    bool HasCurrentUserApplied,
    string? CurrentUserRequestStatus)
{
    public int RemainingSlots => Math.Max(0, SlotCount - FilledSlots);

    public bool CanApply =>
        string.Equals(Status, "open", StringComparison.OrdinalIgnoreCase)
        && RemainingSlots > 0
        && !HasCurrentUserApplied;
}

/// <summary>
/// Display contract for a project post card in Explore, Home, and Bookmarks.
/// </summary>
public sealed record PostCardViewModel(
    int Id,
    string Title,
    string Category,
    string CategoryLabel,
    string DescriptionExcerpt,
    string? EventName,
    DateOnly? DeadlineDate,
    string? DeadlineLabel,
    string Status,
    int OwnerId,
    string OwnerName,
    string OwnerInitials,
    string? OwnerMajor,
    int? OwnerBatchYear,
    bool IsBookmarked,
    bool IsOwner,
    int TotalSlots,
    int FilledSlots,
    int OpenRolesCount,
    IReadOnlyList<OpenRoleViewModel> OpenRoles,
    IReadOnlyList<SkillBadgeViewModel> Skills,
    DateTimeOffset CreatedAt);

/// <summary>
/// View contract for the Explore Squads directory page (/Posts).
/// </summary>
public sealed record PostListViewModel(
    IReadOnlyList<PostCardViewModel> Posts,
    string? SearchQuery,
    string? SelectedCategory,
    string? SelectedSkill,
    string SelectedStatus,
    int TotalMatchingCount,
    int TotalOpenSquadsCount,
    IReadOnlyList<FilterOptionViewModel> CategoryOptions,
    IReadOnlyList<SkillOptionViewModel> AvailableSkills,
    int Page,
    int PageSize,
    int TotalPages,
    int ShowingFrom,
    int ShowingTo)
{
    public bool HasPreviousPage => Page > 1;

    public bool HasNextPage => Page < TotalPages;

    public bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(SearchQuery)
        || !string.IsNullOrWhiteSpace(SelectedCategory)
        || !string.IsNullOrWhiteSpace(SelectedSkill)
        || !string.Equals(SelectedStatus, "open", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// View contract for a single project post details page (/Posts/Details/{id}).
/// </summary>
public sealed record PostDetailViewModel(
    int Id,
    string Title,
    string Category,
    string CategoryLabel,
    string Description,
    string? EventName,
    DateOnly? DeadlineDate,
    string? DeadlineLabel,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool IsBookmarked,
    bool IsOwner,
    bool IsAuthenticated,
    int OwnerId,
    string OwnerFullName,
    string OwnerInitials,
    string? OwnerNrp,
    string? OwnerMajor,
    int? OwnerBatchYear,
    string? OwnerBio,
    [property: SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "View model URL rendered in Razor templates.")]
    string? OwnerGitHubUrl,
    [property: SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "View model URL rendered in Razor templates.")]
    string? OwnerPortfolioUrl,
    bool OwnerIsOpenToTeam,
    int TotalSlots,
    int FilledSlots,
    int RemainingSlots,
    int PendingRequestsCount,
    IReadOnlyList<OpenRoleViewModel> OpenRoles,
    IReadOnlyList<SkillOptionViewModel> AvailableSkills,
    JoinRequestInputModel JoinRequestForm,
    OpenRoleInputModel NewRoleForm);

/// <summary>
/// Form contract for creating or editing a project post (/Posts/Create, /Posts/Edit/{id}).
/// </summary>
public sealed class PostFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Squad title is required.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "Title must be between 3 and 120 characters.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Category is required.")]
    public string Category { get; set; } = "hackathon";

    [StringLength(120, ErrorMessage = "Event name must be at most 120 characters.")]
    public string? EventName { get; set; }

    [DataType(DataType.Date)]
    public DateOnly? DeadlineDate { get; set; }

    [Required]
    public string Status { get; set; } = "open";

    [Required(ErrorMessage = "Description is required.")]
    [StringLength(2000, MinimumLength = 15, ErrorMessage = "Description must be between 15 and 2000 characters.")]
    public string Description { get; set; } = string.Empty;

    public Collection<OpenRoleInputModel> Roles { get; } = [];

    public IReadOnlyList<SkillOptionViewModel> AvailableSkills { get; set; } = [];

    public IReadOnlyList<FilterOptionViewModel> CategoryOptions { get; set; } = [];

    public IReadOnlyList<FilterOptionViewModel> StatusOptions { get; set; } = [];
}

/// <summary>
/// Form contract for creating or editing an open role slot.
/// </summary>
public sealed class OpenRoleInputModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Role title is required.")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "Role title must be between 2 and 80 characters.")]
    public string Title { get; set; } = string.Empty;

    [StringLength(400, ErrorMessage = "Role description must be at most 400 characters.")]
    public string? Description { get; set; }

    [Range(1, 20, ErrorMessage = "Slot count must be between 1 and 20.")]
    public int SlotCount { get; set; } = 1;

    public string Status { get; set; } = "open";

    public Collection<int> SelectedSkillIds { get; } = [];
}

/// <summary>
/// Form contract for submitting a join request to an open role (/Posts/Apply).
/// </summary>
public sealed class JoinRequestInputModel
{
    [Required]
    public int ProjectPostId { get; set; }

    [Required(ErrorMessage = "Please choose an open role to apply for.")]
    public int OpenRoleId { get; set; }

    [Required(ErrorMessage = "Please include a short pitch explaining your background and interest.")]
    [StringLength(1000, MinimumLength = 10, ErrorMessage = "Your pitch must be between 10 and 1000 characters.")]
    public string Message { get; set; } = string.Empty;
}
