namespace TeamUp.Web.Domain;

/// <summary>
/// Competition or project recruitment post (project_posts table).
/// </summary>
public sealed class ProjectPost
{
    public int Id { get; set; }

    public int OwnerId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Category { get; set; } = "hackathon";

    public string Description { get; set; } = string.Empty;

    public string? EventName { get; set; }

    public DateOnly? DeadlineDate { get; set; }

    public string Status { get; set; } = "open";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser? Owner { get; set; }

    public ICollection<OpenRole> OpenRoles { get; } = [];

    public ICollection<Bookmark> Bookmarks { get; } = [];
}
