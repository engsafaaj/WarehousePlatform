using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Catalog.Domain;

/// <summary>
/// A catalog item (SKU). Owns its barcodes, UOM conversions, and packaging levels.
/// Tracking flags (lot/serial/expiry) are freely editable while no movements exist; after movements
/// they may only change via the controlled tracking-change operation (hard-enforced in PHASE-04).
/// </summary>
public sealed class Item : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<ItemBarcode> _barcodes = [];
    private readonly List<ItemUomConversion> _uomConversions = [];
    private readonly List<ItemPackagingLevel> _packagingLevels = [];

    private Item() : base(default!) { Sku = null!; NameEn = null!; } // EF

    private Item(Guid id, Guid organizationId, string sku, string nameEn, string? nameAr, Guid baseUomId, Guid? categoryId) : base(id)
    {
        OrganizationId = organizationId;
        Sku = sku;
        NameEn = nameEn;
        NameAr = nameAr;
        BaseUomId = baseUomId;
        CategoryId = categoryId;
        Status = ItemStatus.Active;
    }

    public Guid OrganizationId { get; private set; }
    public string Sku { get; private set; }
    public string NameEn { get; private set; }
    public string? NameAr { get; private set; }
    public Guid BaseUomId { get; private set; }
    public Guid? CategoryId { get; private set; }
    public ItemStatus Status { get; private set; }

    public bool LotTracked { get; private set; }
    public bool SerialTracked { get; private set; }
    public bool ExpiryTracked { get; private set; }
    public int? ShelfLifeDays { get; private set; }
    public string? StorageConditions { get; private set; }
    public string? HazardClass { get; private set; }
    public string? AbcClass { get; private set; }
    public int Version { get; private set; }

    public IReadOnlyCollection<ItemBarcode> Barcodes => _barcodes.AsReadOnly();
    public IReadOnlyCollection<ItemUomConversion> UomConversions => _uomConversions.AsReadOnly();
    public IReadOnlyCollection<ItemPackagingLevel> PackagingLevels => _packagingLevels.AsReadOnly();

    public static Item Create(Guid organizationId, string sku, string nameEn, string? nameAr, Guid baseUomId, Guid? categoryId) =>
        new(Guid.NewGuid(), organizationId, sku.Trim().ToUpperInvariant(), nameEn.Trim(), nameAr?.Trim(), baseUomId, categoryId);

    /// <summary>Updates descriptive fields. Does NOT touch tracking flags (use the controlled operation).</summary>
    public void UpdateDetails(string nameEn, string? nameAr, Guid? categoryId, ItemStatus status,
        int? shelfLifeDays, string? storageConditions, string? hazardClass, string? abcClass)
    {
        NameEn = nameEn.Trim();
        NameAr = nameAr?.Trim();
        CategoryId = categoryId;
        Status = status;
        ShelfLifeDays = shelfLifeDays;
        StorageConditions = storageConditions?.Trim();
        HazardClass = hazardClass?.Trim();
        AbcClass = abcClass?.Trim();
    }

    /// <summary>
    /// Controlled tracking-flag change. Callers must hold <c>catalog.item.tracking.change</c> and,
    /// once movements exist (PHASE-04), pass the "no movements" guard. PHASE-03 applies it directly.
    /// </summary>
    public void SetTrackingFlags(bool lotTracked, bool serialTracked, bool expiryTracked)
    {
        LotTracked = lotTracked;
        SerialTracked = serialTracked;
        ExpiryTracked = expiryTracked;
    }

    public Result AddBarcode(string code, BarcodeType type, bool primary)
    {
        var trimmed = code.Trim();
        if (_barcodes.Any(b => string.Equals(b.Code, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            return Result.Failure(new Error("item.barcode_duplicate", "This barcode already exists on the item."));
        }

        var makePrimary = primary || _barcodes.Count == 0;
        if (makePrimary)
        {
            foreach (var existing in _barcodes)
            {
                existing.SetPrimary(false);
            }
        }

        _barcodes.Add(new ItemBarcode(Guid.NewGuid(), OrganizationId, Id, trimmed, type, makePrimary));
        return Result.Success();
    }

    public Result RemoveBarcode(Guid barcodeId)
    {
        var barcode = _barcodes.FirstOrDefault(b => b.Id == barcodeId);
        if (barcode is null)
        {
            return Result.Failure(new Error("item.barcode_not_found", "Barcode not found on the item."));
        }

        _barcodes.Remove(barcode);
        if (barcode.IsPrimary && _barcodes.Count > 0)
        {
            _barcodes[0].SetPrimary(true);
        }

        return Result.Success();
    }

    /// <summary>Replaces the UOM conversions. Star model: each alt UOM converts directly to the base UOM.</summary>
    public Result SetUomConversions(IReadOnlyCollection<(Guid UomId, decimal FactorToBase)> conversions)
    {
        foreach (var conversion in conversions)
        {
            if (conversion.UomId == BaseUomId)
            {
                return Result.Failure(new Error("item.uom_base_conversion", "The base UOM cannot have a conversion."));
            }

            if (conversion.FactorToBase <= 0)
            {
                return Result.Failure(new Error("item.uom_factor_invalid", "Conversion factor must be greater than zero."));
            }
        }

        if (conversions.Select(c => c.UomId).Distinct().Count() != conversions.Count)
        {
            return Result.Failure(new Error("item.uom_conflict", "Duplicate/contradictory conversion for a UOM."));
        }

        _uomConversions.Clear();
        foreach (var conversion in conversions)
        {
            _uomConversions.Add(new ItemUomConversion(Id, conversion.UomId, conversion.FactorToBase));
        }

        return Result.Success();
    }

    public Result SetPackagingLevels(IReadOnlyCollection<(string Name, decimal QuantityInBase)> levels)
    {
        foreach (var level in levels)
        {
            if (level.QuantityInBase <= 0)
            {
                return Result.Failure(new Error("item.packaging_quantity_invalid", "Package quantity must be greater than zero."));
            }
        }

        if (levels.Select(l => l.Name.Trim().ToUpperInvariant()).Distinct().Count() != levels.Count)
        {
            return Result.Failure(new Error("item.packaging_duplicate", "Duplicate packaging level name."));
        }

        _packagingLevels.Clear();
        foreach (var level in levels)
        {
            _packagingLevels.Add(new ItemPackagingLevel(Id, level.Name.Trim(), level.QuantityInBase));
        }

        return Result.Success();
    }
}
