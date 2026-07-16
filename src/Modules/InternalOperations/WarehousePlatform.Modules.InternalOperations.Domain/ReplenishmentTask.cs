using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.InternalOperations.Domain;

/// <summary>
/// A basic replenishment task: move stock from a bulk/reserve location to a pick location that fell
/// below a minimum. Completion posts a <c>Move</c> through the engine. The full min/max/reorder engine
/// arrives in PHASE-09; this is the min-threshold seed. See ADR-0010.
/// </summary>
public sealed class ReplenishmentTask : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private ReplenishmentTask() : base(default!) { } // EF

    private ReplenishmentTask(Guid id, Guid organizationId, Guid warehouseId, Guid itemId, decimal quantity,
        Guid fromLocationId, Guid toLocationId) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ItemId = itemId;
        Quantity = quantity;
        FromLocationId = fromLocationId;
        ToLocationId = toLocationId;
        Status = ReplenishmentStatus.Pending;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public Guid FromLocationId { get; private set; }
    public Guid ToLocationId { get; private set; }
    public ReplenishmentStatus Status { get; private set; }
    public int Version { get; private set; }

    public static ReplenishmentTask Create(Guid organizationId, Guid warehouseId, Guid itemId, decimal quantity,
        Guid fromLocationId, Guid toLocationId) =>
        new(Guid.NewGuid(), organizationId, warehouseId, itemId, quantity, fromLocationId, toLocationId);

    public Result Complete()
    {
        if (Status != ReplenishmentStatus.Pending)
        {
            return Result.Failure(new Error("internal.replenishment_not_pending", "Only a pending replenishment task can be completed."));
        }

        Status = ReplenishmentStatus.Completed;
        return Result.Success();
    }
}
