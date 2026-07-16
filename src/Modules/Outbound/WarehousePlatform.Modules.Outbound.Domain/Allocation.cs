using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Outbound.Domain;

/// <summary>
/// A unit of allocated stock for one order line at a specific location/lot (the pick unit). Non-serial
/// allocations hold a reservation; serial-tracked allocations are qty 1 and capture the serial at pick.
/// Picking records the picked quantity (a short pick generates a backorder). See ADR-0011.
/// </summary>
public sealed class Allocation : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private Allocation() : base(default!) { } // EF

    private Allocation(Guid id, Guid organizationId, Guid warehouseId, Guid issueOrderId, Guid issueOrderLineId,
        Guid itemId, Guid? locationId, Guid? lotId, string? lotNumber, decimal quantity, Guid? reservationId, bool serialTracked) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        IssueOrderId = issueOrderId;
        IssueOrderLineId = issueOrderLineId;
        ItemId = itemId;
        LocationId = locationId;
        LotId = lotId;
        LotNumber = lotNumber;
        Quantity = quantity;
        ReservationId = reservationId;
        SerialTracked = serialTracked;
        Status = AllocationStatus.Allocated;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid IssueOrderId { get; private set; }
    public Guid IssueOrderLineId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid? LocationId { get; private set; }
    public Guid? LotId { get; private set; }
    public string? LotNumber { get; private set; }
    public string? SerialNumber { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal PickedQty { get; private set; }
    public Guid? ReservationId { get; private set; }
    public bool SerialTracked { get; private set; }
    public AllocationStatus Status { get; private set; }
    public int Version { get; private set; }

    public static Allocation CreateReserved(Guid organizationId, Guid warehouseId, Guid issueOrderId, Guid issueOrderLineId,
        Guid itemId, Guid locationId, Guid? lotId, string? lotNumber, decimal quantity, Guid reservationId) =>
        new(Guid.NewGuid(), organizationId, warehouseId, issueOrderId, issueOrderLineId, itemId, locationId, lotId, lotNumber, quantity, reservationId, serialTracked: false);

    /// <summary>A serial-tracked allocation (qty 1); location and serial are captured at pick.</summary>
    public static Allocation CreateSerialPlaceholder(Guid organizationId, Guid warehouseId, Guid issueOrderId, Guid issueOrderLineId, Guid itemId) =>
        new(Guid.NewGuid(), organizationId, warehouseId, issueOrderId, issueOrderLineId, itemId, null, null, null, 1m, null, serialTracked: true);

    /// <summary>Records a pick. For serial-tracked allocations a serial number and location are required.</summary>
    public Result Pick(decimal pickedQty, string? serialNumber, Guid? locationId)
    {
        if (Status != AllocationStatus.Allocated)
        {
            return Result.Failure(new Error("outbound.allocation_not_pickable", "Only an allocated line can be picked."));
        }

        if (pickedQty < 0 || pickedQty > Quantity)
        {
            return Result.Failure(new Error("outbound.pick_quantity_invalid", "Picked quantity must be between zero and the allocated quantity."));
        }

        if (SerialTracked)
        {
            if (string.IsNullOrWhiteSpace(serialNumber) || locationId is null)
            {
                return Result.Failure(new Error("outbound.serial_pick_incomplete", "A serial-tracked pick requires a serial number and a location."));
            }

            SerialNumber = serialNumber.Trim();
            LocationId = locationId;
        }

        PickedQty = pickedQty;
        Status = pickedQty < Quantity ? AllocationStatus.ShortPicked : AllocationStatus.Picked;
        return Result.Success();
    }
}
