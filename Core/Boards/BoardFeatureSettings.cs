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
    bool AnalyticsView = true
)
{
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
            AnalyticsView: false
        );
}

public static class BoardFeatureSettingsSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string? Serialize(BoardFeatureSettingsDto? settings) =>
        settings is null ? null : JsonSerializer.Serialize(settings, JsonOptions);

    public static BoardFeatureSettingsDto Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return BoardFeatureSettingsDto.FullDefault;
        }

        try
        {
            return JsonSerializer.Deserialize<BoardFeatureSettingsDto>(json, JsonOptions)
                ?? BoardFeatureSettingsDto.FullDefault;
        }
        catch (JsonException)
        {
            return BoardFeatureSettingsDto.FullDefault;
        }
    }
}
