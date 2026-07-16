using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Catalog.Domain;

/// <summary>A barcode for an item. Unique per organization; one item may have many; exactly one primary.</summary>
public sealed class ItemBarcode : ITenantOwned
{
    private ItemBarcode() { Code = null!; } // EF

    internal ItemBarcode(Guid id, Guid organizationId, Guid itemId, string code, BarcodeType type, bool isPrimary)
    {
        Id = id;
        OrganizationId = organizationId;
        ItemId = itemId;
        Code = code;
        Type = type;
        IsPrimary = isPrimary;
    }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid ItemId { get; private set; }
    public string Code { get; private set; }
    public BarcodeType Type { get; private set; }
    public bool IsPrimary { get; private set; }

    internal void SetPrimary(bool primary) => IsPrimary = primary;
}

/// <summary>A conversion from an alternate UOM to the item's base UOM. Keyed by (ItemId, UomId).</summary>
public sealed class ItemUomConversion
{
    private ItemUomConversion() { } // EF

    internal ItemUomConversion(Guid itemId, Guid uomId, decimal factorToBase)
    {
        ItemId = itemId;
        UomId = uomId;
        FactorToBase = factorToBase;
    }

    public Guid ItemId { get; private set; }
    public Guid UomId { get; private set; }

    /// <summary>How many base units one <see cref="UomId"/> unit equals. decimal(18,6).</summary>
    public decimal FactorToBase { get; private set; }
}

/// <summary>A packaging level for an item (e.g. Case = 12 base). Keyed by (ItemId, Name).</summary>
public sealed class ItemPackagingLevel
{
    private ItemPackagingLevel() { Name = null!; } // EF

    internal ItemPackagingLevel(Guid itemId, string name, decimal quantityInBase)
    {
        ItemId = itemId;
        Name = name;
        QuantityInBase = quantityInBase;
    }

    public Guid ItemId { get; private set; }
    public string Name { get; private set; }

    /// <summary>Base units contained in one package at this level. decimal(18,6).</summary>
    public decimal QuantityInBase { get; private set; }
}
