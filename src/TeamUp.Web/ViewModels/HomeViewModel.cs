namespace TeamUp.Web.ViewModels;

/// <summary>
/// View contract for the landing page.
/// </summary>
public sealed record HomeViewModel(
    string Title,
    string Subtitle,
    IReadOnlyList<string> SampleTags);
