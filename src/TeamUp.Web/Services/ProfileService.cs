using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TeamUp.Web.Data;
using TeamUp.Web.Domain;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Services;

/// <summary>
/// EF Core write service for student profiles and skill proficiencies.
/// </summary>
public sealed class ProfileService(AppDbContext db) : IProfileService
{
    public async Task<ServiceResult> UpdateProfileAsync(
        int currentUserId,
        EditProfileViewModel form,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(form);

        StudentProfile? profile = await db.StudentProfiles
            .Include(p => p.StudentSkills)
            .FirstOrDefaultAsync(p => p.UserId == currentUserId, cancellationToken);

        if (profile is null)
        {
            bool userExists = await db.Users
                .AsNoTracking()
                .AnyAsync(u => u.Id == currentUserId, cancellationToken);

            if (!userExists)
            {
                return new ServiceResult(false, "Profile was not found.");
            }
        }

        string? normalizedNrp = TeamUpFormatting.NormalizeOptionalText(form.Nrp);
        if (normalizedNrp is not null)
        {
            bool duplicateNrp = await db.StudentProfiles
                .AsNoTracking()
                .AnyAsync(p => p.UserId != currentUserId && p.Nrp == normalizedNrp, cancellationToken);

            if (duplicateNrp)
            {
                return new ServiceResult(false, "That NRP is already registered to another student profile.");
            }
        }

        HashSet<int> validSkillIds = (await db.Skills
            .AsNoTracking()
            .Select(s => s.Id)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        DateTime now = DateTime.UtcNow;

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        if (profile is null)
        {
            profile = new StudentProfile
            {
                UserId = currentUserId,
                CreatedAt = now,
            };
            db.StudentProfiles.Add(profile);
        }

        profile.FullName = form.FullName.Trim();
        profile.Nrp = normalizedNrp;
        profile.Major = TeamUpFormatting.NormalizeOptionalText(form.Major);
        profile.BatchYear = form.BatchYear;
        profile.Bio = TeamUpFormatting.NormalizeOptionalText(form.Bio);
        profile.GitHubUrl = TeamUpFormatting.NormalizeOptionalText(form.GitHubUrl);
        profile.PortfolioUrl = TeamUpFormatting.NormalizeOptionalText(form.PortfolioUrl);
        profile.IsOpenToTeam = form.IsOpenToTeam;
        profile.UpdatedAt = now;

        await db.SaveChangesAsync(cancellationToken);

        if (profile.StudentSkills.Count > 0)
        {
            db.StudentSkills.RemoveRange(profile.StudentSkills);
        }

        HashSet<int> seenSkillIds = [];
        foreach (StudentSkillInputModel skillInput in form.Skills.Where(s => s.IsSelected))
        {
            if (!validSkillIds.Contains(skillInput.SkillId) || !seenSkillIds.Add(skillInput.SkillId))
            {
                continue;
            }

            db.StudentSkills.Add(new StudentSkill
            {
                StudentProfileId = profile.Id,
                SkillId = skillInput.SkillId,
                Proficiency = TeamUpFormatting.NormalizeProficiency(skillInput.Proficiency),
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ServiceResult(true, "Student profile and skills updated.");
    }
}
