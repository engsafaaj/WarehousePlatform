using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.InternalOperations.Domain;

/// <summary>
/// A single-step move of stock between two locations in the same warehouse. Posted immediately through
/// the movement engine (a <c>Move</c>); the record exists for traceability and the GET endpoint.
/// </summary>
public sealed class RelocationTask : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private RelocationTask() : base(default!) { } // EF

    private RelocationTask(Guid id, Guid organizationId, Guid warehouseId, Guid itemId, decimal quantity,
        string? lotNumber, string? serialNumber, Guid fromLocationId, Guid toLocationId) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ItemId = itemId;
        Quantity = quantity;
        LotNumber = lotNumber?.Trim();
        SerialNumber = serialNumber?.Trim();
        FromLocationId = fromLocationId;
        ToLocationId = toLocationId;
        Status = RelocationStatus.Posted;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public string? LotNumber { get; private set; }
    public string? SerialNumber { get; private set; }
    public Guid FromLocationId { get; private set; }
    public Guid ToLocationId { get; private set; }
    public RelocationStatus Status { get; private set; }
    public int Version { get; private set; }

    public static RelocationTask Create(Guid organizationId, Guid warehouseId, Guid itemId, decimal quantity,
        string? lotNumber, string? serialNumber, Guid fromLocationId, Guid toLocationId) =>
        new(Guid.NewGuid(), organizationId, warehouseId, itemId, quantity, lotNumber, serialNumber, fromLocationId, toLocationId);

    public Result MarkReversed()
    {
        if (Status != RelocationStatus.Posted)
        {
            return Result.Failure(new Error("internal.relocation_not_posted", "Only a posted relocation can be reversed."));
        }

        Status = RelocationStatus.Reversed;
        return Result.Success();
    }
}
