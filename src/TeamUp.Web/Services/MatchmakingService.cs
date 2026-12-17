using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TeamUp.Web.Data;
using TeamUp.Web.Domain;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Services;

/// <summary>
/// EF Core write service for bookmarks and join requests.
/// </summary>
public sealed class MatchmakingService(AppDbContext db) : IMatchmakingService
{
    public async Task<ServiceResult> ToggleBookmarkAsync(
        int postId,
        int userId,
        CancellationToken cancellationToken = default)
    {
        bool postExists = await db.ProjectPosts
            .AsNoTracking()
            .AnyAsync(p => p.Id == postId, cancellationToken);

        if (!postExists)
        {
            return new ServiceResult(false, "Squad post was not found.");
        }

        Bookmark? existing = await db.Bookmarks
            .FirstOrDefaultAsync(b => b.UserId == userId && b.ProjectPostId == postId, cancellationToken);

        if (existing is not null)
        {
            db.Bookmarks.Remove(existing);
            await db.SaveChangesAsync(cancellationToken);
            return new ServiceResult(true, "Removed squad from saved bookmarks.");
        }

        db.Bookmarks.Add(new Bookmark
        {
            UserId = userId,
            ProjectPostId = postId,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);

        return new ServiceResult(true, "Saved squad to your bookmarks.");
    }

    public async Task<ServiceResult> SubmitJoinRequestAsync(
        int applicantId,
        JoinRequestInputModel input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        OpenRole? role = await db.OpenRoles
            .AsNoTracking()
            .Include(r => r.ProjectPost)
            .FirstOrDefaultAsync(r => r.Id == input.OpenRoleId, cancellationToken);

        if (role is null || role.ProjectPost is null)
        {
            return new ServiceResult(false, "Selected open role was not found.");
        }

        if (role.ProjectPost.OwnerId == applicantId)
        {
            return new ServiceResult(false, "You already lead this squad.");
        }

        if (!string.Equals(role.ProjectPost.Status, "open", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(role.Status, "open", StringComparison.OrdinalIgnoreCase))
        {
            return new ServiceResult(false, "This role is no longer accepting applications.");
        }

        int filledCount = await db.JoinRequests
            .AsNoTracking()
            .CountAsync(jr => jr.OpenRoleId == role.Id && jr.Status == "accepted", cancellationToken);

        if (filledCount >= role.SlotCount)
        {
            return new ServiceResult(false, "All slots for this role are already filled.");
        }

        bool duplicateActive = await db.JoinRequests
            .AsNoTracking()
            .AnyAsync(
                jr => jr.OpenRoleId == role.Id
                    && jr.ApplicantId == applicantId
                    && (jr.Status == "pending" || jr.Status == "accepted"),
                cancellationToken);

        if (duplicateActive)
        {
            return new ServiceResult(false, "You already have an active application for this role.");
        }

        string pitch = input.Message.Trim();
        if (string.IsNullOrWhiteSpace(pitch))
        {
            return new ServiceResult(false, "Please include a short pitch message.");
        }

        DateTime now = DateTime.UtcNow;
        JoinRequest request = new()
        {
            OpenRoleId = role.Id,
            ApplicantId = applicantId,
            Message = pitch,
            Status = "pending",
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.JoinRequests.Add(request);
        await db.SaveChangesAsync(cancellationToken);

        return new ServiceResult(true, $"Join request sent for \"{role.Title}\".", request.Id);
    }

    public async Task<ServiceResult> ReviewJoinRequestAsync(
        int requestId,
        int reviewerUserId,
        bool accept,
        CancellationToken cancellationToken = default)
    {
        JoinRequest? request = await db.JoinRequests
            .Include(jr => jr.OpenRole)
                .ThenInclude(r => r!.ProjectPost)
            .Include(jr => jr.Applicant)
                .ThenInclude(a => a!.StudentProfile)
            .FirstOrDefaultAsync(jr => jr.Id == requestId, cancellationToken);

        if (request is null)
        {
            return new ServiceResult(false, "Join request was not found.");
        }

        OpenRole? role = request.OpenRole;
        ProjectPost? post = role?.ProjectPost;
        if (role is null || post is null || post.OwnerId != reviewerUserId)
        {
            return new ServiceResult(false, "Only the squad lead can review this join request.");
        }

        if (!string.Equals(request.Status, "pending", StringComparison.OrdinalIgnoreCase))
        {
            return new ServiceResult(false, "This join request has already been processed.");
        }

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        int acceptedCount = await db.JoinRequests
            .CountAsync(jr => jr.OpenRoleId == role.Id && jr.Status == "accepted", cancellationToken);

        if (accept && acceptedCount >= role.SlotCount)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ServiceResult(false, "All slots for this role are already filled.");
        }

        DateTime now = DateTime.UtcNow;
        request.Status = accept ? "accepted" : "rejected";
        request.ReviewedAt = now;
        request.UpdatedAt = now;

        if (accept && acceptedCount + 1 >= role.SlotCount)
        {
            role.Status = "filled";
            role.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        string applicantName = request.Applicant?.StudentProfile?.FullName
            ?? request.Applicant?.UserName
            ?? "Student";

        string actionVerb = accept ? "Accepted" : "Declined";
        return new ServiceResult(true, $"{actionVerb} {applicantName}'s request for {role.Title}.");
    }

    public async Task<ServiceResult> WithdrawJoinRequestAsync(
        int requestId,
        int applicantUserId,
        CancellationToken cancellationToken = default)
    {
        JoinRequest? request = await db.JoinRequests
            .FirstOrDefaultAsync(jr => jr.Id == requestId, cancellationToken);

        if (request is null)
        {
            return new ServiceResult(false, "Application was not found.");
        }

        if (request.ApplicantId != applicantUserId)
        {
            return new ServiceResult(false, "You can only withdraw your own applications.");
        }

        if (!string.Equals(request.Status, "pending", StringComparison.OrdinalIgnoreCase))
        {
            return new ServiceResult(false, "Only pending applications can be withdrawn.");
        }

        request.Status = "withdrawn";
        request.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        return new ServiceResult(true, "Application withdrawn.");
    }
}
