using System.Text.Json;

namespace App.Core.Boards;

public sealed record BoardFeatureSettingsDto(
    bool Priority = true,
    bool StoryPoints = true,
    bool Dates = true,
    bool CoverBanner = true,
    bool Labels = true,
    bool Assignees = true,
    bool WorkItemTypes = true,
    bool Hierarchy = true,
    bool Checklists = true,
    bool TimeTracking = true,
    bool Attachments = true,
    bool Links = true,
    bool Comments = true,
    bool Activity = true,
    bool ColumnAge = true,
    bool Recurrence = false,
    bool TreeView = true,
    bool CalendarView = true,
    bool AnalyticsView = true,
    bool PromptForResolutionOnDone = false,
    IReadOnlyList<string>? ResolutionOptions = null,
    int? InitialColumnCardLimit = BoardFeatureSettingsDto.DefaultInitialColumnCardLimit
)
{
    public const int DefaultInitialColumnCardLimit = 15;
    public const int ColumnLoadMoreBatchSize = 20;

    public static int NormalizeInitialColumnCardLimit(int? limit)
    {
        if (!limit.HasValue)
        {
            return DefaultInitialColumnCardLimit;
        }

        if (limit.Value <= 0)
        {
            return 0;
        }

        return Math.Clamp(limit.Value, 1, 500);
    }

    public static IReadOnlyList<string> DefaultResolutionOptions { get; } =
    ["Completed", "Won't Do", "Duplicate", "Cannot Reproduce"];

    public static IReadOnlyList<string> NormalizeResolutionOptions(IReadOnlyList<string>? options)
    {
        if (options is null || options.Count == 0)
        {
            return DefaultResolutionOptions;
        }

        var normalized = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in options)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var trimmed = raw.Trim();
            if (trimmed.Length > 80)
            {
                trimmed = trimmed[..80].Trim();
            }

            if (trimmed.Length == 0 || !seen.Add(trimmed))
            {
                continue;
            }

            normalized.Add(trimmed);
            if (normalized.Count >= 20)
            {
                break;
            }
        }

        return normalized.Count > 0 ? normalized : DefaultResolutionOptions;
    }

    public static BoardFeatureSettingsDto FullDefault { get; } = new();

    public static BoardFeatureSettingsDto MinimalChores { get; } =
        new(
            Priority: false,
            StoryPoints: false,
            Dates: false,
            CoverBanner: false,
            Labels: false,
            Assignees: false,
            WorkItemTypes: false,
            Hierarchy: false,
            Checklists: false,
            TimeTracking: false,
            Attachments: false,
            Links: false,
            Comments: false,
            Activity: true,
            ColumnAge: false,
            Recurrence: true,
            TreeView: false,
            CalendarView: false,
            AnalyticsView: false,
            PromptForResolutionOnDone: false,
            ResolutionOptions: null,
            InitialColumnCardLimit: DefaultInitialColumnCardLimit
        );
}

public static class BoardFeatureSettingsSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string? Serialize(BoardFeatureSettingsDto? settings)
    {
        if (settings is null)
        {
            return null;
        }

        var sanitized = settings with
        {
            ResolutionOptions = settings.ResolutionOptions is not null
                ? BoardFeatureSettingsDto.NormalizeResolutionOptions(settings.ResolutionOptions)
                : null,
            InitialColumnCardLimit = BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(
                settings.InitialColumnCardLimit
            ),
        };

        return JsonSerializer.Serialize(sanitized, JsonOptions);
    }

    public static BoardFeatureSettingsDto Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return BoardFeatureSettingsDto.FullDefault;
        }

        try
        {
            var parsed =
                JsonSerializer.Deserialize<BoardFeatureSettingsDto>(json, JsonOptions)
                ?? BoardFeatureSettingsDto.FullDefault;

            return parsed with
            {
                ResolutionOptions = parsed.ResolutionOptions is not null
                    ? BoardFeatureSettingsDto.NormalizeResolutionOptions(parsed.ResolutionOptions)
                    : null,
                InitialColumnCardLimit = BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(
                    parsed.InitialColumnCardLimit
                ),
            };
        }
        catch (JsonException)
        {
            return BoardFeatureSettingsDto.FullDefault;
        }
    }
}
