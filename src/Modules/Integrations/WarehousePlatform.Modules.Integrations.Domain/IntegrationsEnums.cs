namespace WarehousePlatform.Modules.Integrations.Domain;

/// <summary>Outbox message lifecycle for at-least-once delivery.</summary>
public enum OutboxStatus
{
    Pending = 1,
    Dispatched = 2,
    DeadLettered = 3,
}

public enum WebhookDeliveryStatus
{
    Pending = 1,
    Succeeded = 2,
    Failed = 3,
    DeadLettered = 4,
}
