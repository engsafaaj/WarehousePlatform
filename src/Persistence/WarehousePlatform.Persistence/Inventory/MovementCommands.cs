using WarehousePlatform.Modules.Inventory.Domain;

namespace WarehousePlatform.Persistence.Inventory;

/// <summary>A request to post a stock movement in the item's base UOM.</summary>
public sealed record PostMovementCommand(
    Guid WarehouseId,
    Guid ItemId,
    MovementType MovementType,
    Guid? FromLocationId,
    Guid? ToLocationId,
    string? LotNumber,
    DateOnly? LotExpiry,
    string? SerialNumber,
    decimal Quantity,
    decimal? UnitCost,
    Guid? ReasonCodeId,
    string? DocumentType,
    Guid? DocumentId,
    string? IdempotencyKey,
    bool AllowNegative = false);

public sealed record ReserveCommand(
    Guid WarehouseId,
    Guid ItemId,
    Guid LocationId,
    string? LotNumber,
    string? SerialNumber,
    decimal Quantity,
    string? DocumentRef,
    string? IdempotencyKey);

/// <summary>Snapshot of an affected balance row (for responses and idempotency storage).</summary>
public sealed record BalanceSnapshot(
    Guid Id, Guid WarehouseId, Guid ItemId, Guid LocationId, Guid? LotId, Guid? SerialId,
    decimal OnHand, decimal Available, decimal Reserved, decimal Blocked, decimal Quarantined, int Version);

public sealed record MovementResult(IReadOnlyList<Guid> TransactionIds, IReadOnlyList<BalanceSnapshot> Balances);

public sealed record ReservationResult(Guid ReservationId, BalanceSnapshot Balance);
