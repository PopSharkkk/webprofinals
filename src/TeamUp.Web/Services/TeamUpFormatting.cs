using System.Globalization;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Services;

/// <summary>
/// Shared normalization, label formatting, and option builders for TeamUp services.
/// </summary>
internal static class TeamUpFormatting
{
    public const int DefaultPageSize = 12;

    public static readonly string[] SampleSkillTags =
    [
        "C#",
        "ASP.NET Core",
        "UI/UX",
        "PyTorch",
        "Figma",
        "Pitching",
    ];

    public static readonly string[] CompetitionTrackNames =
    [
        "GEMASTIK",
        "PKM",
        "COMPFEST",
        "SCHEMATICS",
        "GARUDA HACKS",
        "COURSE FINALS",
    ];

    public static readonly string[] PostCategoryOrder =
    [
        "hackathon",
        "gemastik",
        "pkm",
        "course_project",
        "other",
    ];

    public static readonly string[] PostStatusOrder =
    [
        "open",
        "closed",
        "archived",
    ];

    public static readonly string[] SkillCategoryOrder =
    [
        "engineering",
        "design",
        "data_ai",
        "business",
        "other",
    ];

    private static readonly HashSet<string> ValidPostCategories = new(PostCategoryOrder, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidPostStatuses = new(PostStatusOrder, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidRoleStatuses = new(["open", "filled", "closed"], StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidProficiencies = new(["beginner", "intermediate", "advanced"], StringComparer.OrdinalIgnoreCase);

    public static string NormalizePostCategory(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "hackathon";
        }

        string normalized = value.Trim().ToLowerInvariant();
        return ValidPostCategories.Contains(normalized) ? normalized : "other";
    }

    public static string NormalizePostStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "open";
        }

        string normalized = value.Trim().ToLowerInvariant();
        return ValidPostStatuses.Contains(normalized) ? normalized : "open";
    }

    public static string NormalizeRoleStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "open";
        }

        string normalized = value.Trim().ToLowerInvariant();
        return ValidRoleStatuses.Contains(normalized) ? normalized : "open";
    }

    public static string NormalizeProficiency(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "intermediate";
        }

        string normalized = value.Trim().ToLowerInvariant();
        return ValidProficiencies.Contains(normalized) ? normalized : "intermediate";
    }

    public static string NormalizeDashboardTab(string? tab)
    {
        return tab?.Trim().ToLowerInvariant() switch
        {
            "incoming" => "incoming",
            "applications" => "applications",
            "bookmarks" => "bookmarks",
            _ => "squads",
        };
    }

    public static string? NormalizeOptionalText(string? value)
    {
        string? trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    public static string GetCategoryLabel(string category)
    {
        return category.ToLowerInvariant() switch
        {
            "hackathon" => "Hackathon",
            "gemastik" => "Gemastik",
            "pkm" => "PKM",
            "course_project" => "Course Project",
            _ => "Other",
        };
    }

    public static string GetSkillCategoryLabel(string category)
    {
        return category.ToLowerInvariant() switch
        {
            "engineering" => "Engineering",
            "design" => "Design & UI/UX",
            "data_ai" => "Data & AI",
            "business" => "Business & Pitch",
            _ => "Other",
        };
    }

    public static string? FormatDeadlineLabel(DateOnly? deadlineDate)
    {
        return deadlineDate?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
    }

    public static string BuildExcerpt(string description, int maxLength = 150)
    {
        string compact = description.Trim().ReplaceLineEndings(" ");
        if (compact.Length <= maxLength)
        {
            return compact;
        }

        return string.Concat(compact[..(maxLength - 3)].TrimEnd(), "...");
    }

    public static string BuildInitials(string fullName)
    {
        string[] parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => "ST",
            1 => parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant(),
            _ => string.Concat(parts[0][0], parts[^1][0]).ToUpperInvariant(),
        };
    }

    public static DateTimeOffset ToUtcOffset(DateTime value)
    {
        return new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc));
    }

    public static DateTimeOffset? ToUtcOffset(DateTime? value)
    {
        return value is null ? null : ToUtcOffset(value.Value);
    }

    public static IReadOnlyList<FilterOptionViewModel> BuildPostFormCategoryOptions()
    {
        return PostCategoryOrder
            .Select(category => new FilterOptionViewModel(category, GetCategoryLabel(category)))
            .ToList();
    }

    public static IReadOnlyList<FilterOptionViewModel> BuildPostFormStatusOptions()
    {
        return
        [
            new("open", "Open"),
            new("closed", "Closed"),
            new("archived", "Archived"),
        ];
    }
}
