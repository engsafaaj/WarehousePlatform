using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Inventory.Domain;

/// <summary>A lot/batch of a lot-tracked item, carrying expiry for FEFO selection.</summary>
public sealed class Lot : Entity<Guid>, ITenantOwned, IAuditable
{
    private Lot() : base(default!) { LotNumber = null!; } // EF

    private Lot(Guid id, Guid organizationId, Guid itemId, string lotNumber, DateOnly? expiryDate, DateOnly? manufactureDate, string? supplierRef) : base(id)
    {
        OrganizationId = organizationId;
        ItemId = itemId;
        LotNumber = lotNumber;
        ExpiryDate = expiryDate;
        ManufactureDate = manufactureDate;
        SupplierRef = supplierRef;
    }

    public Guid OrganizationId { get; private set; }
    public Guid ItemId { get; private set; }
    public string LotNumber { get; private set; }
    public DateOnly? ExpiryDate { get; private set; }
    public DateOnly? ManufactureDate { get; private set; }
    public string? SupplierRef { get; private set; }

    public static Lot Create(Guid organizationId, Guid itemId, string lotNumber, DateOnly? expiryDate, DateOnly? manufactureDate, string? supplierRef) =>
        new(Guid.NewGuid(), organizationId, itemId, lotNumber.Trim(), expiryDate, manufactureDate, supplierRef?.Trim());
}
