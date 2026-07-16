using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Inbound.Domain;

/// <summary>
/// A putaway task: move received stock from the receiving location to storage. Suggest-then-confirm;
/// completion posts a Move movement through the engine. Never auto-executes.
/// </summary>
public sealed class PutawayTask : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private PutawayTask() : base(default!) { } // EF

    private PutawayTask(Guid id, Guid organizationId, Guid warehouseId, Guid itemId, decimal quantity, string? lotNumber, string? serialNumber, Guid fromLocationId, Guid goodsReceiptLineId) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ItemId = itemId;
        Quantity = quantity;
        LotNumber = lotNumber;
        SerialNumber = serialNumber;
        FromLocationId = fromLocationId;
        GoodsReceiptLineId = goodsReceiptLineId;
        Status = PutawayStatus.Pending;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public string? LotNumber { get; private set; }
    public string? SerialNumber { get; private set; }
    public Guid FromLocationId { get; private set; }
    public Guid? SuggestedLocationId { get; private set; }
    public Guid? ToLocationId { get; private set; }
    public PutawayStatus Status { get; private set; }
    public Guid GoodsReceiptLineId { get; private set; }
    public int Version { get; private set; }

    public static PutawayTask Create(Guid organizationId, Guid warehouseId, Guid itemId, decimal quantity, string? lotNumber, string? serialNumber, Guid fromLocationId, Guid goodsReceiptLineId) =>
        new(Guid.NewGuid(), organizationId, warehouseId, itemId, quantity, lotNumber, serialNumber, fromLocationId, goodsReceiptLineId);

    public void Suggest(Guid locationId) => SuggestedLocationId = locationId;

    public Result Complete(Guid toLocationId)
    {
        if (Status != PutawayStatus.Pending)
        {
            return Result.Failure(new Error("inbound.putaway_not_pending", "Only a pending putaway task can be completed."));
        }

        ToLocationId = toLocationId;
        Status = PutawayStatus.Completed;
        return Result.Success();
    }
}
