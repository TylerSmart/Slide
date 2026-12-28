namespace App.Core.Cards;

public interface ITimeTrackingService
{
    Task<ActiveTimerDto?> GetActiveTimerAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    );

    Task<CardTimeEntryDto> StartTimerAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        StartTimerRequest? request = null,
        CancellationToken cancellationToken = default
    );

    Task<CardTimeEntryDto> StopTimerAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid entryId,
        CancellationToken cancellationToken = default
    );

    Task<CardTimeEntryDto> LogManualTimeAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        CreateManualTimeEntryRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardTimeEntryDto> UpdateTimeEntryAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid entryId,
        UpdateTimeEntryRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardTimeSummaryDto> GetBoardTimeSummaryAsync(
        Guid userId,
        Guid boardId,
        int? days = null,
        CancellationToken cancellationToken = default
    );

    Task<int> ScanRunawayTimersAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    );

    Task DeleteTimeEntryAsync(
        Guid userId,
        Guid boardId,
        Guid cardId,
        Guid entryId,
        CancellationToken cancellationToken = default
    );
}
