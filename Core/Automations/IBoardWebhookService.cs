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
}
