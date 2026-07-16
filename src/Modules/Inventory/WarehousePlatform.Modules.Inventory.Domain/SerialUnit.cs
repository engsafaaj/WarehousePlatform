using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Inventory.Domain;

/// <summary>
/// A serialized unit. Exists in exactly one location/status at a time. Unique per (org, item, serial).
/// </summary>
public sealed class SerialUnit : Entity<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private SerialUnit() : base(default!) { SerialNumber = null!; } // EF

    private SerialUnit(Guid id, Guid organizationId, Guid itemId, string serialNumber, Guid? locationId, Guid? lotId, StockStatus status) : base(id)
    {
        OrganizationId = organizationId;
        ItemId = itemId;
        SerialNumber = serialNumber;
        CurrentLocationId = locationId;
        LotId = lotId;
        Status = status;
    }

    public Guid OrganizationId { get; private set; }
    public Guid ItemId { get; private set; }
    public string SerialNumber { get; private set; }
    public Guid? CurrentLocationId { get; private set; }
    public Guid? LotId { get; private set; }
    public StockStatus Status { get; private set; }
    public int Version { get; private set; }

    /// <summary>Receives the serial into stock. Fails if it is already on hand.</summary>
    public static Result<SerialUnit> Receive(SerialUnit? existing, Guid organizationId, Guid itemId, string serialNumber, Guid locationId, Guid? lotId)
    {
        if (existing is not null && existing.Status != StockStatus.Issued)
        {
            return Result.Failure<SerialUnit>(new Error("inventory.serial_already_on_hand", "The serial is already on hand."));
        }

        if (existing is not null)
        {
            existing.CurrentLocationId = locationId;
            existing.LotId = lotId;
            existing.Status = StockStatus.Available;
            return Result.Success(existing);
        }

        return Result.Success(new SerialUnit(Guid.NewGuid(), organizationId, itemId, serialNumber.Trim(), locationId, lotId, StockStatus.Available));
    }

    public Result Issue()
    {
        if (Status == StockStatus.Issued)
        {
            return Result.Failure(new Error("inventory.serial_already_issued", "The serial has already been issued."));
        }

        Status = StockStatus.Issued;
        CurrentLocationId = null;
        return Result.Success();
    }

    public void MoveTo(Guid locationId) => CurrentLocationId = locationId;

    public void SetStatus(StockStatus status) => Status = status;
}
