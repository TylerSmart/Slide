namespace App.Core.Maintenance;

public interface IHousekeepingService
{
    Task<int> RunDailyHousekeepingAsync(CancellationToken cancellationToken = default);
}
