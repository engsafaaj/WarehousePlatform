using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Inventory.Domain;

/// <summary>A soft reservation of Available stock at a StockKey.</summary>
public sealed class Reservation : Entity<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private Reservation() : base(default!) { } // EF

    private Reservation(Guid id, Guid organizationId, Guid warehouseId, Guid itemId, Guid locationId, Guid? lotId, Guid? serialId, decimal quantity, string? documentRef) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ItemId = itemId;
        LocationId = locationId;
        LotId = lotId;
        SerialId = serialId;
        Quantity = quantity;
        DocumentRef = documentRef;
        Status = ReservationStatus.Active;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid LocationId { get; private set; }
    public Guid? LotId { get; private set; }
    public Guid? SerialId { get; private set; }
    public decimal Quantity { get; private set; }
    public ReservationStatus Status { get; private set; }
    public string? DocumentRef { get; private set; }
    public int Version { get; private set; }

    public static Reservation Create(Guid organizationId, Guid warehouseId, Guid itemId, Guid locationId, Guid? lotId, Guid? serialId, decimal quantity, string? documentRef) =>
        new(Guid.NewGuid(), organizationId, warehouseId, itemId, locationId, lotId, serialId, quantity, documentRef);

    public Result Release()
    {
        if (Status != ReservationStatus.Active)
        {
            return Result.Failure(new Error("inventory.reservation_not_active", "Only an active reservation can be released."));
        }

        Status = ReservationStatus.Released;
        return Result.Success();
    }

    public Result Confirm()
    {
        if (Status != ReservationStatus.Active)
        {
            return Result.Failure(new Error("inventory.reservation_not_active", "Only an active reservation can be confirmed."));
        }

        Status = ReservationStatus.Confirmed;
        return Result.Success();
    }
}
