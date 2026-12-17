namespace App.Core.Calendar;

public interface ICalendarFeedService
{
    Task<CalendarFeedTokenDto> GetFeedStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    );

    Task<CalendarFeedTokenDto> GenerateOrRotateTokenAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    );

    Task RevokeTokenAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<string> RenderIcsFeedByTokenAsync(
        string token,
        CancellationToken cancellationToken = default
    );
}
