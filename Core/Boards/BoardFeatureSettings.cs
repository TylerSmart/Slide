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
    bool PromptForResolutionOnDone = true,
    IReadOnlyList<string>? ResolutionOptions = null,
    int? InitialColumnCardLimit = BoardFeatureSettingsDto.DefaultInitialColumnCardLimit,
    string? DefaultCardSortField = null,
    string? DefaultCardSortDirection = null,
    string? DefaultViewMode = null,
    int? DoneCardRetentionDays = BoardFeatureSettingsDto.DefaultDoneCardRetentionDays,
    bool IncludeUnassignedInFocus = false,
    bool AutoStopTimersOnDone = true,
    bool StrictHierarchyLevels = false,
    bool WarnOnCompleteBlocked = true,
    bool TimelineView = true
)
{
    public const int DefaultInitialColumnCardLimit = 15;
    public const int DefaultDoneCardRetentionDays = 0;
    public const int ColumnLoadMoreBatchSize = 20;

    public static string? NormalizeDefaultViewMode(
        string? mode,
        bool treeView,
        bool calendarView,
        bool analyticsView,
        bool timelineView = true
    )
    {
        if (string.IsNullOrWhiteSpace(mode))
        {
            return null;
        }

        return mode.Trim().ToLowerInvariant() switch
        {
            "board" => null,
            "list" => "list",
            "tree" when treeView => "tree",
            "calendar" when calendarView => "calendar",
            "timeline" when timelineView => "timeline",
            "analytics" when analyticsView => "analytics",
            _ => null,
        };
    }

    public static (string? Field, string? Direction) NormalizeDefaultCardSort(
        string? field,
        string? direction
    )
    {
        if (string.IsNullOrWhiteSpace(field))
        {
            return (null, null);
        }

        var normalizedField = BoardCardSort.NormalizeField(field);
        if (normalizedField == BoardCardSort.Manual)
        {
            return (null, null);
        }

        return (normalizedField, BoardCardSort.NormalizeDirection(normalizedField, direction));
    }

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

    public static int NormalizeDoneCardRetentionDays(int? days)
    {
        if (!days.HasValue || days.Value <= 0)
        {
            return 0;
        }

        return Math.Clamp(days.Value, 1, 3650);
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
            Dates: true,
            CoverBanner: false,
            Labels: true,
            Assignees: true,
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
            InitialColumnCardLimit: DefaultInitialColumnCardLimit,
            DefaultCardSortField: null,
            DefaultCardSortDirection: null,
            DefaultViewMode: null,
            DoneCardRetentionDays: DefaultDoneCardRetentionDays,
            IncludeUnassignedInFocus: true,
            AutoStopTimersOnDone: true,
            StrictHierarchyLevels: false,
            WarnOnCompleteBlocked: true,
            TimelineView: false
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

        var (defaultSortField, defaultSortDirection) =
            BoardFeatureSettingsDto.NormalizeDefaultCardSort(
                settings.DefaultCardSortField,
                settings.DefaultCardSortDirection
            );

        var sanitized = settings with
        {
            ResolutionOptions = settings.ResolutionOptions is not null
                ? BoardFeatureSettingsDto.NormalizeResolutionOptions(settings.ResolutionOptions)
                : null,
            InitialColumnCardLimit = BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(
                settings.InitialColumnCardLimit
            ),
            DoneCardRetentionDays = BoardFeatureSettingsDto.NormalizeDoneCardRetentionDays(
                settings.DoneCardRetentionDays
            ),
            DefaultCardSortField = defaultSortField,
            DefaultCardSortDirection = defaultSortDirection,
            DefaultViewMode = BoardFeatureSettingsDto.NormalizeDefaultViewMode(
                settings.DefaultViewMode,
                settings.TreeView,
                settings.CalendarView,
                settings.AnalyticsView,
                settings.TimelineView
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

            var (defaultSortField, defaultSortDirection) =
                BoardFeatureSettingsDto.NormalizeDefaultCardSort(
                    parsed.DefaultCardSortField,
                    parsed.DefaultCardSortDirection
                );

            return parsed with
            {
                ResolutionOptions = parsed.ResolutionOptions is not null
                    ? BoardFeatureSettingsDto.NormalizeResolutionOptions(parsed.ResolutionOptions)
                    : null,
                InitialColumnCardLimit = BoardFeatureSettingsDto.NormalizeInitialColumnCardLimit(
                    parsed.InitialColumnCardLimit
                ),
                DoneCardRetentionDays = BoardFeatureSettingsDto.NormalizeDoneCardRetentionDays(
                    parsed.DoneCardRetentionDays
                ),
                DefaultCardSortField = defaultSortField,
                DefaultCardSortDirection = defaultSortDirection,
                DefaultViewMode = BoardFeatureSettingsDto.NormalizeDefaultViewMode(
                    parsed.DefaultViewMode,
                    parsed.TreeView,
                    parsed.CalendarView,
                    parsed.AnalyticsView,
                    parsed.TimelineView
                ),
            };
        }
        catch (JsonException)
        {
            return BoardFeatureSettingsDto.FullDefault;
        }
    }
}
