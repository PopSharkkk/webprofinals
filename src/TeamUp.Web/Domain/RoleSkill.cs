namespace TeamUp.Web.Domain;

/// <summary>
/// Join entity linking an open role to a required skill (role_skills table).
/// </summary>
public sealed class RoleSkill
{
    public int OpenRoleId { get; set; }

    public int SkillId { get; set; }

    public OpenRole? OpenRole { get; set; }

    public Skill? Skill { get; set; }
}
