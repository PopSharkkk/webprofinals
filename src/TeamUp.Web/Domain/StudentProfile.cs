using System.Diagnostics.CodeAnalysis;

namespace TeamUp.Web.Domain;

/// <summary>
/// Student profile and availability metadata (student_profiles table).
/// </summary>
public sealed class StudentProfile
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string? Nrp { get; set; }

    public string? Major { get; set; }

    public int? BatchYear { get; set; }

    public string? Bio { get; set; }

    [SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "Persisted URL column in student_profiles table.")]
    public string? GitHubUrl { get; set; }

    [SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "Persisted URL column in student_profiles table.")]
    public string? PortfolioUrl { get; set; }

    public bool IsOpenToTeam { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser? User { get; set; }

    public ICollection<StudentSkill> StudentSkills { get; } = [];
}
