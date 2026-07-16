using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Inventory.Domain;

/// <summary>
/// The stock-balance projection for one StockKey (org, warehouse, item, location, lot?, serial?).
/// Maintained only by the movement engine; rebuildable from the ledger. Invariant:
/// <c>OnHand == Available + Reserved + Blocked + Quarantined</c>, and every bucket is non-negative.
/// Status-changing movements shift quantity between buckets and leave OnHand unchanged.
/// </summary>
public sealed class StockBalance : Entity<Guid>, ITenantOwned, IConcurrencyVersioned
{
    private StockBalance() : base(default!) { } // EF

    private StockBalance(Guid id, Guid organizationId, Guid warehouseId, Guid itemId, Guid locationId, Guid? lotId, Guid? serialId) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ItemId = itemId;
        LocationId = locationId;
        LotId = lotId;
        SerialId = serialId;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid LocationId { get; private set; }
    public Guid? LotId { get; private set; }
    public Guid? SerialId { get; private set; }

    public decimal OnHand { get; private set; }
    public decimal Available { get; private set; }
    public decimal Reserved { get; private set; }
    public decimal Blocked { get; private set; }
    public decimal Quarantined { get; private set; }
    public int Version { get; private set; }

    public static StockBalance CreateEmpty(Guid organizationId, Guid warehouseId, Guid itemId, Guid locationId, Guid? lotId, Guid? serialId) =>
        new(Guid.NewGuid(), organizationId, warehouseId, itemId, locationId, lotId, serialId);

    /// <summary>Overwrites the buckets from a ledger rebuild. Only the reconciliation service uses this.</summary>
    public void OverwriteFromRebuild(decimal onHand, decimal available, decimal reserved, decimal blocked, decimal quarantined)
    {
        OnHand = onHand;
        Available = available;
        Reserved = reserved;
        Blocked = blocked;
        Quarantined = quarantined;
    }

    public bool InvariantHolds() =>
        OnHand == Available + Reserved + Blocked + Quarantined
        && OnHand >= 0 && Available >= 0 && Reserved >= 0 && Blocked >= 0 && Quarantined >= 0;

    public void Receive(decimal quantity)
    {
        OnHand += quantity;
        Available += quantity;
    }

    public Result Issue(decimal quantity, bool allowNegative)
    {
        if (!allowNegative && Available < quantity)
        {
            return Insufficient();
        }

        OnHand -= quantity;
        Available -= quantity;
        return Result.Success();
    }

    public Result Reserve(decimal quantity)
    {
        if (Available < quantity)
        {
            return Insufficient();
        }

        Available -= quantity;
        Reserved += quantity;
        return Result.Success();
    }

    public Result ReleaseReservation(decimal quantity)
    {
        if (Reserved < quantity)
        {
            return Result.Failure(new Error("inventory.reserved_insufficient", "Not enough reserved quantity to release."));
        }

        Reserved -= quantity;
        Available += quantity;
        return Result.Success();
    }

    public Result ConfirmReservation(decimal quantity)
    {
        if (Reserved < quantity)
        {
            return Result.Failure(new Error("inventory.reserved_insufficient", "Not enough reserved quantity to confirm."));
        }

        Reserved -= quantity;
        OnHand -= quantity;
        return Result.Success();
    }

    public Result Block(decimal quantity)
    {
        if (Available < quantity)
        {
            return Insufficient();
        }

        Available -= quantity;
        Blocked += quantity;
        return Result.Success();
    }

    public Result Unblock(decimal quantity)
    {
        if (Blocked < quantity)
        {
            return Result.Failure(new Error("inventory.blocked_insufficient", "Not enough blocked quantity to release."));
        }

        Blocked -= quantity;
        Available += quantity;
        return Result.Success();
    }

    public Result Quarantine(decimal quantity)
    {
        if (Available < quantity)
        {
            return Insufficient();
        }

        Available -= quantity;
        Quarantined += quantity;
        return Result.Success();
    }

    public Result ReleaseQuarantine(decimal quantity)
    {
        if (Quarantined < quantity)
        {
            return Result.Failure(new Error("inventory.quarantined_insufficient", "Not enough quarantined quantity to release."));
        }

        Quarantined -= quantity;
        Available += quantity;
        return Result.Success();
    }

    public Result Adjust(decimal delta, bool allowNegative)
    {
        if (!allowNegative && (OnHand + delta < 0 || Available + delta < 0))
        {
            return Insufficient();
        }

        OnHand += delta;
        Available += delta;
        return Result.Success();
    }

    private static Result Insufficient() =>
        Result.Failure(new Error("inventory.insufficient_stock", "Insufficient available stock for this operation."));
}
