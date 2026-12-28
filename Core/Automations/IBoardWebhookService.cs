namespace App.Core.Automations;

public interface IBoardWebhookService
{
    Task<IReadOnlyList<BoardWebhookDto>> ListWebhooksAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardWebhookDto> CreateWebhookAsync(
        Guid userId,
        Guid boardId,
        CreateBoardWebhookRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardWebhookDto> UpdateWebhookAsync(
        Guid userId,
        Guid boardId,
        Guid webhookId,
        UpdateBoardWebhookRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteWebhookAsync(
        Guid userId,
        Guid boardId,
        Guid webhookId,
        CancellationToken cancellationToken = default
    );

    Task<WebhookSendResult> SendTestAsync(
        Guid userId,
        Guid boardId,
        Guid webhookId,
        CancellationToken cancellationToken = default
    );

    Task DispatchBoardEventAsync(
        Guid boardId,
        string eventType,
        string summary,
        object? data = null,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<BoardWebhookDeliveryDto>> ListDeliveriesAsync(
        Guid userId,
        Guid boardId,
        int limit = 50,
        CancellationToken cancellationToken = default
    );

    Task<BoardWebhookDeliveryDto> ReplayDeliveryAsync(
        Guid userId,
        Guid boardId,
        Guid deliveryId,
        CancellationToken cancellationToken = default
    );

    Task<int> ProcessPendingDeliveriesAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<BoardInboundWebhookDto>> ListInboundWebhooksAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<CreatedBoardInboundWebhookDto> CreateInboundWebhookAsync(
        Guid userId,
        Guid boardId,
        CreateBoardInboundWebhookRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteInboundWebhookAsync(
        Guid userId,
        Guid boardId,
        Guid inboundWebhookId,
        CancellationToken cancellationToken = default
    );

    Task<InboundWebhookResultDto> ReceiveInboundWebhookAsync(
        string token,
        string rawBody,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken = default
    );
}
