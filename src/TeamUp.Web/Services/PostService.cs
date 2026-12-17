using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TeamUp.Web.Data;
using TeamUp.Web.Domain;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Services;

/// <summary>
/// EF Core write service for project posts and open roles.
/// </summary>
public sealed class PostService(AppDbContext db) : IPostService
{
    public async Task<ServiceResult> CreatePostAsync(
        int ownerId,
        PostFormViewModel form,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(form);

        bool ownerExists = await db.Users
            .AsNoTracking()
            .AnyAsync(u => u.Id == ownerId, cancellationToken);

        if (!ownerExists)
        {
            return new ServiceResult(false, "Signed-in account could not be found.");
        }

        List<OpenRoleInputModel> validRoles = form.Roles
            .Where(r => !string.IsNullOrWhiteSpace(r.Title))
            .ToList();

        if (validRoles.Count == 0)
        {
            return new ServiceResult(false, "Add at least one open role before publishing your squad.");
        }

        HashSet<int> validSkillIds = (await db.Skills
            .AsNoTracking()
            .Select(s => s.Id)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        DateTime now = DateTime.UtcNow;

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        ProjectPost post = new()
        {
            OwnerId = ownerId,
            Title = form.Title.Trim(),
            Category = TeamUpFormatting.NormalizePostCategory(form.Category),
            Description = form.Description.Trim(),
            EventName = TeamUpFormatting.NormalizeOptionalText(form.EventName),
            DeadlineDate = form.DeadlineDate,
            Status = "open",
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.ProjectPosts.Add(post);
        await db.SaveChangesAsync(cancellationToken);

        foreach (OpenRoleInputModel roleInput in validRoles)
        {
            OpenRole role = new()
            {
                ProjectPostId = post.Id,
                Title = roleInput.Title.Trim(),
                Description = TeamUpFormatting.NormalizeOptionalText(roleInput.Description),
                SlotCount = Math.Clamp(roleInput.SlotCount, 1, 20),
                Status = "open",
                CreatedAt = now,
                UpdatedAt = now,
            };

            db.OpenRoles.Add(role);
            await db.SaveChangesAsync(cancellationToken);

            AttachRoleSkills(role.Id, roleInput.SelectedSkillIds, validSkillIds);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ServiceResult(true, "Squad post published successfully.", post.Id);
    }

    public async Task<ServiceResult> UpdatePostAsync(
        int postId,
        int ownerId,
        PostFormViewModel form,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(form);

        ProjectPost? post = await db.ProjectPosts
            .Include(p => p.OpenRoles)
                .ThenInclude(r => r.RoleSkills)
            .FirstOrDefaultAsync(p => p.Id == postId, cancellationToken);

        if (post is null)
        {
            return new ServiceResult(false, "Squad post was not found.");
        }

        if (post.OwnerId != ownerId)
        {
            return new ServiceResult(false, "Only the squad lead can edit this post.");
        }

        List<OpenRoleInputModel> submittedRoles = form.Roles
            .Where(r => !string.IsNullOrWhiteSpace(r.Title))
            .ToList();

        if (submittedRoles.Count == 0)
        {
            return new ServiceResult(false, "A squad must keep at least one open role.");
        }

        HashSet<int> validSkillIds = (await db.Skills
            .AsNoTracking()
            .Select(s => s.Id)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        DateTime now = DateTime.UtcNow;

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        post.Title = form.Title.Trim();
        post.Category = TeamUpFormatting.NormalizePostCategory(form.Category);
        post.EventName = TeamUpFormatting.NormalizeOptionalText(form.EventName);
        post.DeadlineDate = form.DeadlineDate;
        post.Status = TeamUpFormatting.NormalizePostStatus(form.Status);
        post.Description = form.Description.Trim();
        post.UpdatedAt = now;

        HashSet<int> keptRoleIds = [];

        foreach (OpenRoleInputModel roleInput in submittedRoles)
        {
            int slotCount = Math.Clamp(roleInput.SlotCount, 1, 20);
            string roleStatus = TeamUpFormatting.NormalizeRoleStatus(roleInput.Status);

            if (roleInput.Id is int existingRoleId)
            {
                OpenRole? existingRole = post.OpenRoles.FirstOrDefault(r => r.Id == existingRoleId);
                if (existingRole is not null)
                {
                    existingRole.Title = roleInput.Title.Trim();
                    existingRole.Description = TeamUpFormatting.NormalizeOptionalText(roleInput.Description);
                    existingRole.SlotCount = slotCount;
                    existingRole.Status = roleStatus;
                    existingRole.UpdatedAt = now;

                    db.RoleSkills.RemoveRange(existingRole.RoleSkills);
                    AttachRoleSkills(existingRole.Id, roleInput.SelectedSkillIds, validSkillIds);
                    keptRoleIds.Add(existingRole.Id);
                    continue;
                }
            }

            OpenRole newRole = new()
            {
                ProjectPostId = post.Id,
                Title = roleInput.Title.Trim(),
                Description = TeamUpFormatting.NormalizeOptionalText(roleInput.Description),
                SlotCount = slotCount,
                Status = roleStatus,
                CreatedAt = now,
                UpdatedAt = now,
            };

            db.OpenRoles.Add(newRole);
            await db.SaveChangesAsync(cancellationToken);

            AttachRoleSkills(newRole.Id, roleInput.SelectedSkillIds, validSkillIds);
            keptRoleIds.Add(newRole.Id);
        }

        List<OpenRole> removedRoles = post.OpenRoles
            .Where(r => !keptRoleIds.Contains(r.Id))
            .ToList();

        if (removedRoles.Count > 0)
        {
            db.OpenRoles.RemoveRange(removedRoles);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ServiceResult(true, "Squad post updated.", post.Id);
    }

    public async Task<ServiceResult> DeletePostAsync(
        int postId,
        int ownerId,
        CancellationToken cancellationToken = default)
    {
        ProjectPost? post = await db.ProjectPosts
            .FirstOrDefaultAsync(p => p.Id == postId, cancellationToken);

        if (post is null)
        {
            return new ServiceResult(false, "Squad post was not found.");
        }

        if (post.OwnerId != ownerId)
        {
            return new ServiceResult(false, "Only the squad lead can delete this post.");
        }

        db.ProjectPosts.Remove(post);
        await db.SaveChangesAsync(cancellationToken);

        return new ServiceResult(true, "Squad post deleted.");
    }

    public async Task<ServiceResult> AddRoleAsync(
        int postId,
        int ownerId,
        OpenRoleInputModel input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        ProjectPost? post = await db.ProjectPosts
            .FirstOrDefaultAsync(p => p.Id == postId, cancellationToken);

        if (post is null)
        {
            return new ServiceResult(false, "Squad post was not found.");
        }

        if (post.OwnerId != ownerId)
        {
            return new ServiceResult(false, "Only the squad lead can add open roles.");
        }

        if (string.IsNullOrWhiteSpace(input.Title))
        {
            return new ServiceResult(false, "Role title is required.");
        }

        HashSet<int> validSkillIds = (await db.Skills
            .AsNoTracking()
            .Select(s => s.Id)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        DateTime now = DateTime.UtcNow;

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        OpenRole role = new()
        {
            ProjectPostId = postId,
            Title = input.Title.Trim(),
            Description = TeamUpFormatting.NormalizeOptionalText(input.Description),
            SlotCount = Math.Clamp(input.SlotCount, 1, 20),
            Status = "open",
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.OpenRoles.Add(role);
        post.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        AttachRoleSkills(role.Id, input.SelectedSkillIds, validSkillIds);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ServiceResult(true, $"Added open role \"{role.Title}\".", role.Id);
    }

    public async Task<(ServiceResult Result, int? ProjectPostId)> DeleteRoleAsync(
        int roleId,
        int ownerId,
        CancellationToken cancellationToken = default)
    {
        OpenRole? role = await db.OpenRoles
            .Include(r => r.ProjectPost)
            .FirstOrDefaultAsync(r => r.Id == roleId, cancellationToken);

        if (role is null)
        {
            return (new ServiceResult(false, "Open role was not found."), null);
        }

        if (role.ProjectPost is null || role.ProjectPost.OwnerId != ownerId)
        {
            return (new ServiceResult(false, "Only the squad lead can remove this role."), role.ProjectPostId);
        }

        int postId = role.ProjectPostId;
        string roleTitle = role.Title;

        role.ProjectPost.UpdatedAt = DateTime.UtcNow;
        db.OpenRoles.Remove(role);
        await db.SaveChangesAsync(cancellationToken);

        return (new ServiceResult(true, $"Removed role \"{roleTitle}\"."), postId);
    }

    private void AttachRoleSkills(int openRoleId, IEnumerable<int> selectedSkillIds, HashSet<int> validSkillIds)
    {
        foreach (int skillId in selectedSkillIds.Distinct())
        {
            if (!validSkillIds.Contains(skillId))
            {
                continue;
            }

            db.RoleSkills.Add(new RoleSkill
            {
                OpenRoleId = openRoleId,
                SkillId = skillId,
            });
        }
    }
}
