namespace App.Core.Analytics;

public interface IBoardAnalyticsService
{
    Task<BoardFlowAnalyticsDto> GetBoardAnalyticsAsync(
        Guid userId,
        Guid boardId,
        int windowDays = 30,
        CancellationToken cancellationToken = default
    );
}
