using System.Text.Json;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Exceptions;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace App.Data.Services;

public sealed class BoardWebhookService(
    AppDbContext dbContext,
    IWebhookSender webhookSender,
    ILogger<BoardWebhookService> logger
) : IBoardWebhookService
{
    public async Task<IReadOnlyList<BoardWebhookDto>> ListWebhooksAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: true,
            cancellationToken
        );

        var webhooks = await dbContext
            .BoardWebhooks.AsNoTracking()
            .Where(w => w.BoardId == boardId)
            .ToListAsync(cancellationToken);

        return webhooks
            .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .Select(MapDto)
            .ToList();
    }

    public async Task<BoardWebhookDto> CreateWebhookAsync(
        Guid userId,
        Guid boardId,
        CreateBoardWebhookRequest request,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: false,
            cancellationToken
        );

        var name = ValidateName(request.Name);
        var url = ValidateUrl(request.Url);
        var events = NormalizeEvents(request.Events);

        var entity = new BoardWebhook
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = name,
            Url = url,
            Format = request.Format,
            IsEnabled = request.IsEnabled,
            Secret = string.IsNullOrWhiteSpace(request.Secret) ? null : request.Secret.Trim(),
            EventsJson = JsonSerializer.Serialize(events),
        };

        dbContext.BoardWebhooks.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapDto(entity);
    }

    public async Task<BoardWebhookDto> UpdateWebhookAsync(
        Guid userId,
        Guid boardId,
        Guid webhookId,
        UpdateBoardWebhookRequest request,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: false,
            cancellationToken
        );

        var entity =
            await dbContext.BoardWebhooks.FirstOrDefaultAsync(
                w => w.Id == webhookId && w.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Webhook '{webhookId}' was not found.");

        entity.Name = ValidateName(request.Name);
        entity.Url = ValidateUrl(request.Url);
        entity.Format = request.Format;
        entity.IsEnabled = request.IsEnabled;
        entity.EventsJson = JsonSerializer.Serialize(NormalizeEvents(request.Events));

        if (request.ClearSecret)
        {
            entity.Secret = null;
        }
        else if (!string.IsNullOrWhiteSpace(request.Secret))
        {
            entity.Secret = request.Secret.Trim();
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapDto(entity);
    }

    public async Task DeleteWebhookAsync(
        Guid userId,
        Guid boardId,
        Guid webhookId,
        CancellationToken cancellationToken = default
    )
    {
        await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: false,
            cancellationToken
        );

        var entity =
            await dbContext.BoardWebhooks.FirstOrDefaultAsync(
                w => w.Id == webhookId && w.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Webhook '{webhookId}' was not found.");

        dbContext.BoardWebhooks.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<WebhookSendResult> SendTestAsync(
        Guid userId,
        Guid boardId,
        Guid webhookId,
        CancellationToken cancellationToken = default
    )
    {
        var (board, _) = await KanbanAccessHelper.RequireBoardAccessAsync(
            dbContext,
            userId,
            boardId,
            BoardRole.Owner,
            asNoTracking: true,
            cancellationToken
        );

        var webhook =
            await dbContext.BoardWebhooks.FirstOrDefaultAsync(
                w => w.Id == webhookId && w.BoardId == boardId,
                cancellationToken
            ) ?? throw new NotFoundException($"Webhook '{webhookId}' was not found.");

        var payload = new WebhookDispatchPayload(
            board.Id,
            board.Title,
            "WebhookTest",
            $"Test webhook delivery from '{board.Title}'",
            DateTimeOffset.UtcNow,
            new { board.Id, board.KeyPrefix }
        );

        var result = await DeliverAsync(webhook, payload, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return result;
    }

    public async Task DispatchBoardEventAsync(
        Guid boardId,
        string eventType,
        string summary,
        object? data = null,
        CancellationToken cancellationToken = default
    )
    {
        var webhooks = await dbContext
            .BoardWebhooks.Where(w => w.BoardId == boardId && w.IsEnabled)
            .ToListAsync(cancellationToken);
        if (webhooks.Count == 0)
        {
            return;
        }

        var boardTitle =
            await dbContext
                .Boards.AsNoTracking()
                .Where(b => b.Id == boardId)
                .Select(b => b.Title)
                .FirstOrDefaultAsync(cancellationToken)
            ?? "Slide Board";

        var payload = new WebhookDispatchPayload(
            boardId,
            boardTitle,
            eventType,
            summary,
            DateTimeOffset.UtcNow,
            data
        );

        var deliveredAny = false;
        foreach (var webhook in webhooks)
        {
            var subscribed = DeserializeEvents(webhook.EventsJson);
            if (
                subscribed.Count > 0
                && !subscribed.Contains("*", StringComparer.OrdinalIgnoreCase)
                && !subscribed.Contains(eventType, StringComparer.OrdinalIgnoreCase)
            )
            {
                continue;
            }

            deliveredAny = true;
            await DeliverAsync(webhook, payload, cancellationToken);
        }

        if (deliveredAny)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<WebhookSendResult> DeliverAsync(
        BoardWebhook webhook,
        WebhookDispatchPayload payload,
        CancellationToken cancellationToken
    )
    {
        WebhookSendResult result;
        try
        {
            result = await webhookSender.SendAsync(
                webhook.Url,
                webhook.Format,
                webhook.Secret,
                payload,
                cancellationToken
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Webhook {WebhookId} failed unexpectedly.", webhook.Id);
            result = new WebhookSendResult(false, 0, ex.Message);
        }

        webhook.LastDeliveredAt = DateTimeOffset.UtcNow;
        webhook.LastStatusCode = result.StatusCode;
        webhook.LastError = result.Success ? null : result.Error;
        return result;
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException(
                "Webhook name cannot be empty.",
                "Invalid webhook name"
            );
        }

        return name.Trim();
    }

    private static string ValidateUrl(string url)
    {
        if (
            string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        )
        {
            throw new DomainValidationException(
                "Webhook URL must be a valid HTTP or HTTPS URL.",
                "Invalid webhook URL"
            );
        }

        return uri.ToString();
    }

    private static List<string> NormalizeEvents(IReadOnlyList<string>? events)
    {
        var list = (events ?? [])
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (list.Count == 0)
        {
            list.Add("*");
        }

        return list;
    }

    private static IReadOnlyList<string> DeserializeEvents(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? ["*"];
        }
        catch (JsonException)
        {
            return ["*"];
        }
    }

    private static BoardWebhookDto MapDto(BoardWebhook webhook) =>
        new(
            webhook.Id,
            webhook.BoardId,
            webhook.Name,
            webhook.Url,
            webhook.Format,
            webhook.IsEnabled,
            !string.IsNullOrEmpty(webhook.Secret),
            DeserializeEvents(webhook.EventsJson),
            webhook.LastDeliveredAt,
            webhook.LastStatusCode,
            webhook.LastError,
            webhook.CreatedAt,
            webhook.ModifiedAt
        );
}
