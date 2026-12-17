namespace App.Core.Notifications;

public interface IDigestService
{
    Task<int> SendDueDigestsAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    );
}
