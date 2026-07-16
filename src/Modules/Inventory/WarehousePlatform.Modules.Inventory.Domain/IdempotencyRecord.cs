using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Inventory.Domain;

/// <summary>
/// Records the outcome of an idempotent operation. A replay with the same key + request hash returns
/// the stored response; the same key with a different hash is a conflict. Scoped per (org, operation).
/// </summary>
public sealed class IdempotencyRecord : Entity<Guid>, ITenantOwned
{
    private IdempotencyRecord() : base(default!) { Key = null!; Operation = null!; RequestHash = null!; ResponseSnapshot = null!; } // EF

    private IdempotencyRecord(Guid id, Guid organizationId, string key, string operation, string requestHash, string responseSnapshot, DateTimeOffset createdAtUtc) : base(id)
    {
        OrganizationId = organizationId;
        Key = key;
        Operation = operation;
        RequestHash = requestHash;
        ResponseSnapshot = responseSnapshot;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid OrganizationId { get; private set; }
    public string Key { get; private set; }
    public string Operation { get; private set; }
    public string RequestHash { get; private set; }
    public string ResponseSnapshot { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static IdempotencyRecord Create(Guid organizationId, string key, string operation, string requestHash, string responseSnapshot, DateTimeOffset createdAtUtc) =>
        new(Guid.NewGuid(), organizationId, key, operation, requestHash, responseSnapshot, createdAtUtc);
}
