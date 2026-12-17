namespace TeamUp.Web.Domain;

/// <summary>
/// Reusable skill tag catalog entry (skills table).
/// </summary>
public sealed class Skill
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Category { get; set; } = "other";

    public ICollection<StudentSkill> StudentSkills { get; } = [];

    public ICollection<RoleSkill> RoleSkills { get; } = [];
}
