namespace TeamUp.Web.Domain;

/// <summary>
/// Open role slot within a project post (open_roles table).
/// </summary>
public sealed class OpenRole
{
    public int Id { get; set; }

    public int ProjectPostId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int SlotCount { get; set; } = 1;

    public string Status { get; set; } = "open";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ProjectPost? ProjectPost { get; set; }

    public ICollection<RoleSkill> RoleSkills { get; } = [];

    public ICollection<JoinRequest> JoinRequests { get; } = [];
}
