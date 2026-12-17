namespace TeamUp.Web.Domain;

/// <summary>
/// Join entity linking a student profile to a skill with proficiency (student_skills table).
/// </summary>
public sealed class StudentSkill
{
    public int StudentProfileId { get; set; }

    public int SkillId { get; set; }

    public string Proficiency { get; set; } = "intermediate";

    public StudentProfile? StudentProfile { get; set; }

    public Skill? Skill { get; set; }
}
