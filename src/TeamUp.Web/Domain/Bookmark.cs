namespace TeamUp.Web.Domain;

/// <summary>
/// Saved post bookmark per user (bookmarks table).
/// </summary>
public sealed class Bookmark
{
    public int UserId { get; set; }

    public int ProjectPostId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser? User { get; set; }

    public ProjectPost? ProjectPost { get; set; }
}
