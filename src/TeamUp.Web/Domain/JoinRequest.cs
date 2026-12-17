namespace TeamUp.Web.Domain;

/// <summary>
/// Student application to an open role (join_requests table).
/// </summary>
public sealed class JoinRequest
{
    public int Id { get; set; }

    public int OpenRoleId { get; set; }

    public int ApplicantId { get; set; }

    public string Message { get; set; } = string.Empty;

    public string Status { get; set; } = "pending";

    public DateTime? ReviewedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public OpenRole? OpenRole { get; set; }

    public ApplicationUser? Applicant { get; set; }
}
