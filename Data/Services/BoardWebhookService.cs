using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using App.Core.Automations;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Exceptions;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace App.Data.Services;

public sealed class BoardWebhookService(
    AppDbContext dbContext,
    IWebhookSender webhookSender,
    ILogger<BoardWebhookService> logger,
    IServiceProvider? serviceProvider = null,
    IConfiguration? configuration = null
) : IBoardWebhookService
{
    private const int MaxDeliveryAttempts = 3;

    private static readonly JsonSerializerOptions PayloadJsonOptions = new(
        JsonSerializerDefaults.Web
    );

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

        var now = DateTimeOffset.UtcNow;
        var payload = new WebhookDispatchPayload(
            board.Id,
            board.Title,
            "WebhookTest",
            $"Test webhook delivery from '{board.Title}'",
            now,
            new { board.Id, board.KeyPrefix }
        );

        var delivery = new BoardWebhookDelivery
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            WebhookId = webhook.Id,
            EventType = payload.EventType,
            PayloadJson = JsonSerializer.Serialize(payload, PayloadJsonOptions),
            Status = WebhookDeliveryStatus.Pending,
            AttemptCount = 0,
            NextAttemptAt = now,
            CreatedAt = now,
        };
        dbContext.BoardWebhookDeliveries.Add(delivery);

        var result = await DeliverRowAsync(delivery, webhook, payload, now, cancellationToken);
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

        var now = DateTimeOffset.UtcNow;
        var payload = new WebhookDispatchPayload(
            boardId,
            boardTitle,
            eventType,
            summary,
            now,
            data
        );
        var payloadJson = JsonSerializer.Serialize(payload, PayloadJsonOptions);

        var created = new List<(BoardWebhookDelivery Delivery, BoardWebhook Webhook)>();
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

            var delivery = new BoardWebhookDelivery
            {
                Id = Guid.NewGuid(),
                BoardId = boardId,
                WebhookId = webhook.Id,
                EventType = eventType,
                PayloadJson = payloadJson,
                Status = WebhookDeliveryStatus.Pending,
                AttemptCount = 0,
                NextAttemptAt = now,
                CreatedAt = now,
            };
            dbContext.BoardWebhookDeliveries.Add(delivery);
            created.Add((delivery, webhook));
        }

        if (created.Count == 0)
        {
            return;
        }

        var backgroundEnabled = !string.Equals(
            configuration?["BackgroundWorkers:Enabled"],
            "false",
            StringComparison.OrdinalIgnoreCase
        );
        if (!backgroundEnabled)
        {
            foreach (var item in created)
            {
                await DeliverRowAsync(item.Delivery, item.Webhook, payload, now, cancellationToken);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BoardWebhookDeliveryDto>> ListDeliveriesAsync(
        Guid userId,
        Guid boardId,
        int limit = 50,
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

        var clamped = Math.Clamp(limit, 1, 200);
        var rows = await dbContext
            .BoardWebhookDeliveries.AsNoTracking()
            .Include(d => d.Webhook)
            .Where(d => d.BoardId == boardId)
            .OrderByDescending(d => d.CreatedAt)
            .Take(clamped)
            .ToListAsync(cancellationToken);

        return rows.Select(MapDeliveryDto).ToList();
    }

    public async Task<BoardWebhookDeliveryDto> ReplayDeliveryAsync(
        Guid userId,
        Guid boardId,
        Guid deliveryId,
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

        var delivery =
            await dbContext
                .BoardWebhookDeliveries.Include(d => d.Webhook)
                .FirstOrDefaultAsync(
                    d => d.Id == deliveryId && d.BoardId == boardId,
                    cancellationToken
                )
            ?? throw new NotFoundException($"Webhook delivery '{deliveryId}' was not found.");

        var payload = DeserializePayload(delivery);
        var now = DateTimeOffset.UtcNow;
        if (delivery.AttemptCount >= MaxDeliveryAttempts)
        {
            delivery.AttemptCount = MaxDeliveryAttempts - 1;
        }
        delivery.CompletedAt = null;
        await DeliverRowAsync(delivery, delivery.Webhook, payload, now, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapDeliveryDto(delivery);
    }

    public async Task<int> ProcessPendingDeliveriesAsync(
        DateTimeOffset? nowOverride = null,
        CancellationToken cancellationToken = default
    )
    {
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var dueDeliveries = await dbContext
            .BoardWebhookDeliveries.Include(d => d.Webhook)
            .Where(d =>
                (
                    d.Status == WebhookDeliveryStatus.Pending
                    || d.Status == WebhookDeliveryStatus.Failed
                )
                && d.NextAttemptAt <= now
            )
            .OrderBy(d => d.NextAttemptAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        if (dueDeliveries.Count == 0)
        {
            return 0;
        }

        foreach (var delivery in dueDeliveries)
        {
            var payload = DeserializePayload(delivery);
            await DeliverRowAsync(delivery, delivery.Webhook, payload, now, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return dueDeliveries.Count;
    }

    public async Task<IReadOnlyList<BoardInboundWebhookDto>> ListInboundWebhooksAsync(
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

        var list = await dbContext
            .BoardInboundWebhooks.AsNoTracking()
            .Include(w => w.TargetColumn)
            .Where(w => w.BoardId == boardId)
            .ToListAsync(cancellationToken);

        return list.OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .Select(h => MapInboundDto(h))
            .ToList();
    }

    public async Task<CreatedBoardInboundWebhookDto> CreateInboundWebhookAsync(
        Guid userId,
        Guid boardId,
        CreateBoardInboundWebhookRequest request,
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
        var column =
            await dbContext
                .BoardColumns.AsNoTracking()
                .FirstOrDefaultAsync(
                    c => c.Id == request.TargetColumnId && c.BoardId == boardId && !c.IsArchived,
                    cancellationToken
                )
            ?? throw new DomainValidationException(
                "Target column was not found on this board.",
                "Invalid target column"
            );

        if (request.DefaultWorkItemTypeId is { } witId)
        {
            var witExists = await dbContext
                .WorkItemTypes.AsNoTracking()
                .AnyAsync(t => t.Id == witId && t.BoardId == boardId, cancellationToken);
            if (!witExists)
            {
                throw new DomainValidationException(
                    "Default work item type was not found on this board.",
                    "Invalid work item type"
                );
            }
        }

        var tokenBytes = RandomNumberGenerator.GetBytes(24);
        var plaintextToken = $"slide_in_{Convert.ToHexStringLower(tokenBytes)}";
        var tokenHash = ComputeSha256Hex(plaintextToken);

        var entity = new BoardInboundWebhook
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            Name = name,
            Provider = request.Provider,
            TokenHash = tokenHash,
            Secret = string.IsNullOrWhiteSpace(request.Secret) ? null : request.Secret.Trim(),
            TargetColumnId = column.Id,
            DefaultWorkItemTypeId = request.DefaultWorkItemTypeId,
            IsEnabled = request.IsEnabled,
        };

        dbContext.BoardInboundWebhooks.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new CreatedBoardInboundWebhookDto(
            MapInboundDto(entity, column.Title),
            plaintextToken,
            $"/api/webhooks/inbound/{plaintextToken}"
        );
    }

    public async Task DeleteInboundWebhookAsync(
        Guid userId,
        Guid boardId,
        Guid inboundWebhookId,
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
            await dbContext.BoardInboundWebhooks.FirstOrDefaultAsync(
                w => w.Id == inboundWebhookId && w.BoardId == boardId,
                cancellationToken
            )
            ?? throw new NotFoundException($"Inbound webhook '{inboundWebhookId}' was not found.");

        dbContext.BoardInboundWebhooks.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<InboundWebhookResultDto> ReceiveInboundWebhookAsync(
        string token,
        string rawBody,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new NotFoundException("Inbound webhook token is missing.");
        }

        var tokenHash = ComputeSha256Hex(token.Trim());
        var hook =
            await dbContext
                .BoardInboundWebhooks.Include(h => h.Board)
                .Include(h => h.TargetColumn)
                .FirstOrDefaultAsync(
                    h => h.TokenHash == tokenHash && h.IsEnabled && !h.Board.IsArchived,
                    cancellationToken
                )
            ?? throw new NotFoundException("Inbound webhook was not found or is disabled.");

        if (!string.IsNullOrWhiteSpace(hook.Secret))
        {
            VerifyInboundSignatureOrSecret(hook.Secret, rawBody, headers);
        }

        var (title, description, priority) = ParseInboundPayload(hook.Provider, hook.Name, rawBody);
        var cardService =
            serviceProvider?.GetRequiredService<ICardService>()
            ?? throw new InvalidOperationException("ICardService is unavailable.");

        var created = await cardService.CreateCardAsync(
            hook.Board.OwnerId,
            hook.BoardId,
            new CreateCardRequest(
                hook.TargetColumnId,
                Title: title,
                DescriptionMarkdown: description,
                Priority: priority,
                WorkItemTypeId: hook.DefaultWorkItemTypeId
            ),
            cancellationToken
        );

        var createdActivity = await dbContext.CardActivities.FirstOrDefaultAsync(
            a => a.CardId == created.Id && a.EventType == CardActivityType.Created,
            cancellationToken
        );
        if (
            createdActivity is not null
            && string.IsNullOrWhiteSpace(createdActivity.ClientAttribution)
        )
        {
            createdActivity.ClientAttribution = $"Inbound Webhook: {hook.Name}";
        }

        hook.LastReceivedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new InboundWebhookResultDto(
            true,
            created.Id,
            created.CardKey,
            $"Created {created.CardKey}: {created.Title}"
        );
    }

    private async Task<WebhookSendResult> DeliverRowAsync(
        BoardWebhookDelivery delivery,
        BoardWebhook webhook,
        WebhookDispatchPayload payload,
        DateTimeOffset now,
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

        delivery.AttemptCount++;
        delivery.LastStatusCode = result.StatusCode;
        delivery.LastError = result.Success ? null : TruncateError(result.Error);

        if (result.Success)
        {
            delivery.Status = WebhookDeliveryStatus.Succeeded;
            delivery.CompletedAt = now;
        }
        else if (delivery.AttemptCount >= MaxDeliveryAttempts)
        {
            delivery.Status = WebhookDeliveryStatus.DeadLettered;
            delivery.CompletedAt = now;
        }
        else
        {
            delivery.Status = WebhookDeliveryStatus.Failed;
            var backoffSeconds = delivery.AttemptCount == 1 ? 30 : 120;
            delivery.NextAttemptAt = now.AddSeconds(backoffSeconds);
        }

        webhook.LastDeliveredAt = now;
        webhook.LastStatusCode = result.StatusCode;
        webhook.LastError = result.Success ? null : result.Error;
        return result;
    }

    private WebhookDispatchPayload DeserializePayload(BoardWebhookDelivery delivery)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<WebhookDispatchPayload>(
                delivery.PayloadJson,
                PayloadJsonOptions
            );
            if (parsed is not null)
            {
                return parsed;
            }
        }
        catch (JsonException)
        {
            // Fall through to reconstructed payload.
        }

        return new WebhookDispatchPayload(
            delivery.BoardId,
            "Slide Board",
            delivery.EventType,
            $"{delivery.EventType} delivery",
            delivery.CreatedAt
        );
    }

    private static void VerifyInboundSignatureOrSecret(
        string expectedSecret,
        string rawBody,
        IReadOnlyDictionary<string, string> headers
    )
    {
        if (TryGetHeader(headers, "X-Hub-Signature-256", out var hubSig))
        {
            var key = Encoding.UTF8.GetBytes(expectedSecret);
            var payload = Encoding.UTF8.GetBytes(rawBody);
            var expectedHex =
                "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(key, payload));
            if (FixedEquals(hubSig.Trim(), expectedHex))
            {
                return;
            }
        }

        if (TryGetHeader(headers, "X-Slide-Secret", out var slideSecret))
        {
            if (FixedEquals(slideSecret.Trim(), expectedSecret))
            {
                return;
            }
        }

        if (TryGetHeader(headers, "X-Gitlab-Token", out var gitlabSecret))
        {
            if (FixedEquals(gitlabSecret.Trim(), expectedSecret))
            {
                return;
            }
        }

        throw new ForbiddenException("Invalid inbound webhook secret or signature.");
    }

    private static bool TryGetHeader(
        IReadOnlyDictionary<string, string> headers,
        string name,
        out string value
    )
    {
        foreach (var pair in headers)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                value = pair.Value;
                return true;
            }
        }

        value = string.Empty;
        return false;
    }

    private static bool FixedEquals(string a, string b)
    {
        var ab = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        return ab.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ab, bb);
    }

    private static (string Title, string? Description, CardPriority Priority) ParseInboundPayload(
        InboundWebhookProvider provider,
        string hookName,
        string rawBody
    )
    {
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return ($"Inbound event ({hookName})", null, CardPriority.Medium);
        }

        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return ($"Inbound event ({hookName})", rawBody, CardPriority.Medium);
            }

            switch (provider)
            {
                case InboundWebhookProvider.GitHub:
                {
                    if (
                        root.TryGetProperty("issue", out var issue)
                        && issue.ValueKind == JsonValueKind.Object
                    )
                    {
                        var num = TryGetInt(issue, "number");
                        var issueTitle = TryGetString(issue, "title") ?? "GitHub Issue";
                        var url = TryGetString(issue, "html_url");
                        var body = TryGetString(issue, "body");
                        var title = num.HasValue ? $"#{num}: {issueTitle}" : issueTitle;
                        var desc = CombineLines(body, url is null ? null : $"Source: {url}");
                        return (TrimCardTitle(title), desc, CardPriority.Medium);
                    }

                    if (
                        root.TryGetProperty("pull_request", out var pr)
                        && pr.ValueKind == JsonValueKind.Object
                    )
                    {
                        var prTitle = TryGetString(pr, "title") ?? "GitHub PR";
                        var url = TryGetString(pr, "html_url");
                        var body = TryGetString(pr, "body");
                        return (
                            TrimCardTitle($"PR: {prTitle}"),
                            CombineLines(body, url is null ? null : $"Source: {url}"),
                            CardPriority.Medium
                        );
                    }

                    var action = TryGetString(root, "action");
                    var repo =
                        root.TryGetProperty("repository", out var r)
                        && r.ValueKind == JsonValueKind.Object
                            ? TryGetString(r, "full_name")
                            : null;
                    return (
                        TrimCardTitle($"GitHub {action ?? "event"} on {repo ?? hookName}"),
                        null,
                        CardPriority.Medium
                    );
                }

                case InboundWebhookProvider.GitLab:
                {
                    var objKind = TryGetString(root, "object_kind") ?? "event";
                    if (
                        root.TryGetProperty("object_attributes", out var attrs)
                        && attrs.ValueKind == JsonValueKind.Object
                    )
                    {
                        var attrTitle = TryGetString(attrs, "title") ?? $"GitLab {objKind}";
                        var url = TryGetString(attrs, "url");
                        var desc = TryGetString(attrs, "description");
                        return (
                            TrimCardTitle(attrTitle),
                            CombineLines(desc, url is null ? null : $"Source: {url}"),
                            CardPriority.Medium
                        );
                    }
                    return (
                        TrimCardTitle($"GitLab {objKind} ({hookName})"),
                        null,
                        CardPriority.Medium
                    );
                }

                case InboundWebhookProvider.UptimeKuma:
                {
                    var monitorName =
                        root.TryGetProperty("monitor", out var mon)
                        && mon.ValueKind == JsonValueKind.Object
                            ? TryGetString(mon, "name")
                            : null;
                    var msg = TryGetString(root, "msg");
                    var isDown =
                        root.TryGetProperty("heartbeat", out var hb)
                        && hb.ValueKind == JsonValueKind.Object
                        && hb.TryGetProperty("status", out var statusEl)
                        && statusEl.ValueKind == JsonValueKind.Number
                        && statusEl.TryGetInt32(out var st)
                        && st == 0;
                    var title = monitorName is not null
                        ? $"[{(isDown ? "DOWN" : "ALERT")}] {monitorName}"
                        : (msg ?? $"Monitor Alert ({hookName})");
                    return (
                        TrimCardTitle(title),
                        msg,
                        isDown ? CardPriority.Urgent : CardPriority.High
                    );
                }

                default:
                {
                    var title =
                        TryGetString(root, "title")
                        ?? TryGetString(root, "subject")
                        ?? TryGetString(root, "name")
                        ?? $"Inbound webhook ({hookName})";
                    var desc =
                        TryGetString(root, "description")
                        ?? TryGetString(root, "body")
                        ?? TryGetString(root, "message");
                    var priority = ParsePriority(TryGetString(root, "priority"));
                    return (TrimCardTitle(title), desc, priority);
                }
            }
        }
        catch (JsonException)
        {
            return (TrimCardTitle($"Inbound event ({hookName})"), rawBody, CardPriority.Medium);
        }
    }

    private static string TrimCardTitle(string title)
    {
        var t = title.Trim();
        return t.Length > 300 ? t[..300] : t;
    }

    private static string? CombineLines(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a))
            return b;
        if (string.IsNullOrWhiteSpace(b))
            return a;
        return $"{a.Trim()}\n\n{b.Trim()}";
    }

    private static string? TryGetString(JsonElement obj, string prop)
    {
        foreach (var p in obj.EnumerateObject())
        {
            if (
                string.Equals(p.Name, prop, StringComparison.OrdinalIgnoreCase)
                && p.Value.ValueKind == JsonValueKind.String
            )
            {
                var val = p.Value.GetString();
                if (!string.IsNullOrWhiteSpace(val))
                {
                    return val;
                }
            }
        }
        return null;
    }

    private static int? TryGetInt(JsonElement obj, string prop)
    {
        foreach (var p in obj.EnumerateObject())
        {
            if (
                string.Equals(p.Name, prop, StringComparison.OrdinalIgnoreCase)
                && p.Value.ValueKind == JsonValueKind.Number
                && p.Value.TryGetInt32(out var val)
            )
            {
                return val;
            }
        }
        return null;
    }

    private static CardPriority ParsePriority(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "urgent" => CardPriority.Urgent,
            "high" => CardPriority.High,
            "low" => CardPriority.Low,
            "none" => CardPriority.None,
            _ => CardPriority.Medium,
        };

    private static string ComputeSha256Hex(string raw)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexStringLower(bytes);
    }

    private static string? TruncateError(string? err) =>
        string.IsNullOrWhiteSpace(err) ? null : (err.Length > 1000 ? err[..1000] : err);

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

    private static BoardWebhookDeliveryDto MapDeliveryDto(BoardWebhookDelivery delivery) =>
        new(
            delivery.Id,
            delivery.BoardId,
            delivery.WebhookId,
            delivery.Webhook?.Name ?? "Webhook",
            delivery.EventType,
            delivery.Status,
            delivery.AttemptCount,
            delivery.NextAttemptAt,
            delivery.LastStatusCode,
            delivery.LastError,
            delivery.CreatedAt,
            delivery.CompletedAt
        );

    private static BoardInboundWebhookDto MapInboundDto(
        BoardInboundWebhook hook,
        string? targetColumnTitleOverride = null
    ) =>
        new(
            hook.Id,
            hook.BoardId,
            hook.Name,
            hook.Provider,
            hook.TargetColumnId,
            targetColumnTitleOverride ?? hook.TargetColumn?.Title ?? string.Empty,
            hook.DefaultWorkItemTypeId,
            !string.IsNullOrEmpty(hook.Secret),
            hook.IsEnabled,
            hook.LastReceivedAt,
            hook.CreatedAt
        );
}
