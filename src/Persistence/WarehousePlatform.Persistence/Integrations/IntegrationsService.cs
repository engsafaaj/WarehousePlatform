using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Integrations.Domain;

namespace WarehousePlatform.Persistence.Integrations;

/// <summary>
/// Webhook subscriptions and the outbox dispatcher. Events are enqueued to the outbox (written in the same
/// transaction as the domain change) and dispatched at-least-once: each matching active subscription gets a
/// signed (HMAC-SHA256) delivery. Target URLs are SSRF-validated. The actual HTTP send + retry/backoff is a
/// hosted worker (runtime-gated); the domain models the attempt/dead-letter lifecycle. See ADR-0013.
/// </summary>
public sealed class IntegrationsService(WarehouseDbContext db, ICurrentUser currentUser, IClock clock)
{
    public async Task<Result<WebhookSubscription>> CreateWebhookAsync(string url, string secret, string eventTypes, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure<WebhookSubscription>(new Error("no_organization_context", "No organization context."));
        }

        if (!OutboundUrlGuard.IsAllowed(url))
        {
            return Result.Failure<WebhookSubscription>(new Error("integrations.url_not_allowed", "The webhook URL is not allowed (SSRF protection)."));
        }

        var subscription = WebhookSubscription.Create(org, url, secret, eventTypes);
        db.Set<WebhookSubscription>().Add(subscription);
        await db.SaveChangesAsync(ct);
        return Result.Success(subscription);
    }

    /// <summary>Writes an event to the outbox. In production this shares the domain change's transaction.</summary>
    public async Task<OutboxMessage> EnqueueEventAsync(string eventType, string payload, CancellationToken ct)
    {
        var org = currentUser.OrganizationId ?? Guid.Empty;
        var message = OutboxMessage.Create(org, eventType, payload, clock.UtcNow);
        db.Set<OutboxMessage>().Add(message);
        await db.SaveChangesAsync(ct);
        return message;
    }

    /// <summary>Dispatches pending outbox messages: one signed delivery per matching active subscription.</summary>
    public async Task<int> DispatchPendingAsync(CancellationToken ct)
    {
        var pending = await db.Set<OutboxMessage>()
            .Where(m => m.Status == OutboxStatus.Pending && m.Attempts < OutboxMessage.MaxAttempts)
            .OrderBy(m => m.OccurredAtUtc).Take(200).ToListAsync(ct);
        if (pending.Count == 0)
        {
            return 0;
        }

        var subscriptions = await db.Set<WebhookSubscription>().Where(s => s.IsActive).ToListAsync(ct);
        foreach (var message in pending)
        {
            var timestamp = message.OccurredAtUtc.ToUnixTimeSeconds();
            foreach (var subscription in subscriptions.Where(s => s.WantsEvent(message.EventType)))
            {
                var signature = WebhookSigner.Sign(message.Payload, subscription.Secret, timestamp);
                db.Set<WebhookDelivery>().Add(WebhookDelivery.Create(subscription.OrganizationId, subscription.Id, message.Id, signature));
            }

            // The signed deliveries are queued; the HTTP send worker records success/failure (runtime-gated).
            message.RecordAttempt(succeeded: true, clock.UtcNow);
        }

        await db.SaveChangesAsync(ct);
        return pending.Count;
    }
}
