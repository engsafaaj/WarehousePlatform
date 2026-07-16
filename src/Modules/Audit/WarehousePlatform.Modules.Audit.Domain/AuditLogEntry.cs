using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Audit.Domain;

public enum AuditAction
{
    Created = 1,
    Updated = 2,
    Deleted = 3,
}

/// <summary>
/// An immutable audit record. Insert-only: never updated or deleted (enforced in persistence).
/// Separate from application logs. OrganizationId is null for platform-level actions.
/// </summary>
public sealed class AuditLogEntry : Entity<Guid>
{
    private AuditLogEntry() : base(default!) { ActorSubject = null!; EntityType = null!; EntityId = null!; } // EF

    private AuditLogEntry(
        Guid id, Guid? organizationId, string actorSubject, Guid? actorUserId,
        AuditAction action, string entityType, string entityId,
        string? summary, string? correlationId, DateTimeOffset occurredAtUtc) : base(id)
    {
        OrganizationId = organizationId;
        ActorSubject = actorSubject;
        ActorUserId = actorUserId;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        Summary = summary;
        CorrelationId = correlationId;
        OccurredAtUtc = occurredAtUtc;
    }

    public Guid? OrganizationId { get; private set; }
    public string ActorSubject { get; private set; }
    public Guid? ActorUserId { get; private set; }
    public AuditAction Action { get; private set; }
    public string EntityType { get; private set; }
    public string EntityId { get; private set; }
    public string? Summary { get; private set; }
    public string? CorrelationId { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }

    public static AuditLogEntry Record(
        Guid? organizationId, string actorSubject, Guid? actorUserId,
        AuditAction action, string entityType, string entityId,
        string? summary, string? correlationId, DateTimeOffset occurredAtUtc) =>
        new(Guid.NewGuid(), organizationId, actorSubject, actorUserId, action, entityType, entityId,
            summary, correlationId, occurredAtUtc);
}
