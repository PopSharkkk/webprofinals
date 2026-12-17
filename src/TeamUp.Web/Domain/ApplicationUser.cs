using Microsoft.AspNetCore.Identity;

namespace TeamUp.Web.Domain;

/// <summary>
/// Application user account backed by ASP.NET Core Identity (users table).
/// </summary>
public sealed class ApplicationUser : IdentityUser<int>
{
    public DateTime? LastLoginAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public StudentProfile? StudentProfile { get; set; }

    public ICollection<ProjectPost> OwnedPosts { get; } = [];

    public ICollection<JoinRequest> JoinRequests { get; } = [];

    public ICollection<Bookmark> Bookmarks { get; } = [];
}
