using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Integrations.Domain;

/// <summary>
/// A webhook endpoint that receives signed event deliveries. The per-subscription secret signs the payload
/// (HMAC-SHA256); the target URL is SSRF-validated on create/update. See ADR-0013.
/// </summary>
public sealed class WebhookSubscription : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private WebhookSubscription() : base(default!) { Url = null!; Secret = null!; EventTypes = null!; } // EF

    private WebhookSubscription(Guid id, Guid organizationId, string url, string secret, string eventTypes) : base(id)
    {
        OrganizationId = organizationId;
        Url = url;
        Secret = secret;
        EventTypes = eventTypes;
        IsActive = true;
    }

    public Guid OrganizationId { get; private set; }
    public string Url { get; private set; }

    /// <summary>The HMAC signing secret. At-rest encryption is a deployment/DB concern (documented).</summary>
    public string Secret { get; private set; }

    /// <summary>Comma-separated event types this subscription wants ("*" = all).</summary>
    public string EventTypes { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static WebhookSubscription Create(Guid organizationId, string url, string secret, string eventTypes) =>
        new(Guid.NewGuid(), organizationId, url.Trim(), secret, string.IsNullOrWhiteSpace(eventTypes) ? "*" : eventTypes.Trim());

    public void RotateSecret(string secret) => Secret = secret;

    public void SetActive(bool active) => IsActive = active;

    public bool WantsEvent(string eventType) =>
        EventTypes == "*" || EventTypes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(t => string.Equals(t, eventType, StringComparison.OrdinalIgnoreCase) || t == "*");
}

/// <summary>A single (attempted) delivery of an outbox message to a webhook subscription, with its signature.</summary>
public sealed class WebhookDelivery : AggregateRoot<Guid>, ITenantOwned, IConcurrencyVersioned
{
    private WebhookDelivery() : base(default!) { Signature = null!; } // EF

    private WebhookDelivery(Guid id, Guid organizationId, Guid subscriptionId, Guid outboxMessageId, string signature) : base(id)
    {
        OrganizationId = organizationId;
        SubscriptionId = subscriptionId;
        OutboxMessageId = outboxMessageId;
        Signature = signature;
        Status = WebhookDeliveryStatus.Pending;
    }

    public Guid OrganizationId { get; private set; }
    public Guid SubscriptionId { get; private set; }
    public Guid OutboxMessageId { get; private set; }
    public string Signature { get; private set; }
    public WebhookDeliveryStatus Status { get; private set; }
    public int Attempts { get; private set; }
    public int? ResponseCode { get; private set; }
    public int Version { get; private set; }

    public static WebhookDelivery Create(Guid organizationId, Guid subscriptionId, Guid outboxMessageId, string signature) =>
        new(Guid.NewGuid(), organizationId, subscriptionId, outboxMessageId, signature);

    public void RecordResult(bool succeeded, int? responseCode)
    {
        Attempts++;
        ResponseCode = responseCode;
        Status = succeeded ? WebhookDeliveryStatus.Succeeded
            : Attempts >= OutboxMessage.MaxAttempts ? WebhookDeliveryStatus.DeadLettered
            : WebhookDeliveryStatus.Failed;
    }
}
