using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Inventory.Domain;

/// <summary>
/// An immutable, append-only inventory ledger entry — the single source of truth for stock.
/// Never updated or deleted; corrections are made by appending compensating (reversal) entries.
/// </summary>
public sealed class InventoryTransaction : Entity<Guid>, ITenantOwned
{
    private InventoryTransaction() : base(default!) { } // EF

    private InventoryTransaction(
        Guid id, Guid organizationId, Guid warehouseId, Guid itemId, Guid? fromLocationId, Guid? toLocationId,
        Guid? lotId, Guid? serialId, MovementType movementType, StockStatus? statusFrom, StockStatus? statusTo,
        decimal quantity, decimal? unitCost, Guid? reasonCodeId, string? documentType, Guid? documentId,
        Guid? reversesTransactionId, string? idempotencyKey, string? correlationId,
        DateTimeOffset occurredAtUtc, DateTimeOffset postedAtUtc, string postedBy) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ItemId = itemId;
        FromLocationId = fromLocationId;
        ToLocationId = toLocationId;
        LotId = lotId;
        SerialId = serialId;
        MovementType = movementType;
        StatusFrom = statusFrom;
        StatusTo = statusTo;
        Quantity = quantity;
        UnitCost = unitCost;
        ReasonCodeId = reasonCodeId;
        DocumentType = documentType;
        DocumentId = documentId;
        ReversesTransactionId = reversesTransactionId;
        IdempotencyKey = idempotencyKey;
        CorrelationId = correlationId;
        OccurredAtUtc = occurredAtUtc;
        PostedAtUtc = postedAtUtc;
        PostedBy = postedBy;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid? FromLocationId { get; private set; }
    public Guid? ToLocationId { get; private set; }
    public Guid? LotId { get; private set; }
    public Guid? SerialId { get; private set; }
    public MovementType MovementType { get; private set; }
    public StockStatus? StatusFrom { get; private set; }
    public StockStatus? StatusTo { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal? UnitCost { get; private set; }
    public Guid? ReasonCodeId { get; private set; }
    public string? DocumentType { get; private set; }
    public Guid? DocumentId { get; private set; }
    public Guid? ReversesTransactionId { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public string? CorrelationId { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateTimeOffset PostedAtUtc { get; private set; }
    public string PostedBy { get; private set; } = string.Empty;

    public static InventoryTransaction Post(
        Guid organizationId, Guid warehouseId, Guid itemId, Guid? fromLocationId, Guid? toLocationId,
        Guid? lotId, Guid? serialId, MovementType movementType, StockStatus? statusFrom, StockStatus? statusTo,
        decimal quantity, decimal? unitCost, Guid? reasonCodeId, string? documentType, Guid? documentId,
        Guid? reversesTransactionId, string? idempotencyKey, string? correlationId,
        DateTimeOffset occurredAtUtc, DateTimeOffset postedAtUtc, string postedBy) =>
        new(Guid.NewGuid(), organizationId, warehouseId, itemId, fromLocationId, toLocationId, lotId, serialId,
            movementType, statusFrom, statusTo, quantity, unitCost, reasonCodeId, documentType, documentId,
            reversesTransactionId, idempotencyKey, correlationId, occurredAtUtc, postedAtUtc, postedBy);
}
