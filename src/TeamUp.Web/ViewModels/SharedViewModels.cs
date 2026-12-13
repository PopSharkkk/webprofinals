namespace TeamUp.Web.ViewModels;

/// <summary>
/// Display contract for reusable empty-state panels (Partials/_EmptyState.cshtml).
/// </summary>
public sealed record EmptyStateViewModel(
    string Title,
    string Description,
    string? ActionText = null,
    string? ActionHref = null);
