using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Integrations.Domain;

/// <summary>
/// A domain/integration event written in the same transaction as the change it records, then delivered
/// at-least-once by the dispatcher. Retried with backoff; dead-lettered after the attempt cap. See ADR-0013.
/// </summary>
public sealed class OutboxMessage : AggregateRoot<Guid>, ITenantOwned, IConcurrencyVersioned
{
    public const int MaxAttempts = 5;

    private OutboxMessage() : base(default!) { EventType = null!; Payload = null!; } // EF

    private OutboxMessage(Guid id, Guid organizationId, string eventType, string payload, DateTimeOffset occurredAtUtc) : base(id)
    {
        OrganizationId = organizationId;
        EventType = eventType;
        Payload = payload;
        OccurredAtUtc = occurredAtUtc;
        Status = OutboxStatus.Pending;
    }

    public Guid OrganizationId { get; private set; }
    public string EventType { get; private set; }
    public string Payload { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public OutboxStatus Status { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset? DispatchedAtUtc { get; private set; }
    public int Version { get; private set; }

    public static OutboxMessage Create(Guid organizationId, string eventType, string payload, DateTimeOffset occurredAtUtc) =>
        new(Guid.NewGuid(), organizationId, eventType.Trim(), payload, occurredAtUtc);

    /// <summary>Records a dispatch attempt; marks Dispatched on success or DeadLettered after the cap.</summary>
    public void RecordAttempt(bool succeeded, DateTimeOffset nowUtc)
    {
        Attempts++;
        if (succeeded)
        {
            Status = OutboxStatus.Dispatched;
            DispatchedAtUtc = nowUtc;
        }
        else if (Attempts >= MaxAttempts)
        {
            Status = OutboxStatus.DeadLettered;
        }
    }
}
