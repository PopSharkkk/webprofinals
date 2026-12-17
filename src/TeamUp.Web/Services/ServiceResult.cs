namespace TeamUp.Web.Services;

/// <summary>
/// Result wrapper for state-changing backend operations.
/// </summary>
public sealed record ServiceResult(
    bool Succeeded,
    string Message,
    int? CreatedId = null);
