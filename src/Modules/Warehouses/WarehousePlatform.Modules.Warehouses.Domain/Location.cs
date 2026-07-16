using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Warehouses.Domain;

public enum LocationType
{
    Storage = 1,
    Pick = 2,
    Bulk = 3,
    Staging = 4,
    Quarantine = 5,
    Damage = 6,
    Dock = 7,
    Receiving = 8,
    Shipping = 9,
}

public enum DockDirection
{
    Inbound = 1,
    Outbound = 2,
    Both = 3,
}

/// <summary>
/// An addressable location within a warehouse. Code is unique per warehouse. Aisle/rack/level/bin
/// are optional address segments (the deep topology is optional; locations may attach directly to a zone).
/// </summary>
public sealed class Location : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private Location() : base(default!) { Code = null!; } // EF

    private Location(Guid id, Guid organizationId, Guid warehouseId, Guid? zoneId, string code, LocationType type) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ZoneId = zoneId;
        Code = code;
        Type = type;
        IsActive = true;
        IsPickable = type is LocationType.Pick or LocationType.Storage or LocationType.Bulk;
        IsReceivable = type is LocationType.Receiving or LocationType.Staging or LocationType.Storage;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid? ZoneId { get; private set; }
    public string Code { get; private set; }
    public LocationType Type { get; private set; }
    public string? Aisle { get; private set; }
    public string? Rack { get; private set; }
    public string? Level { get; private set; }
    public string? Bin { get; private set; }
    public decimal? MaxWeight { get; private set; }
    public decimal? MaxVolume { get; private set; }
    public bool IsPickable { get; private set; }
    public bool IsReceivable { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static Location Create(Guid organizationId, Guid warehouseId, Guid? zoneId, string code, LocationType type) =>
        new(Guid.NewGuid(), organizationId, warehouseId, zoneId, code.Trim().ToUpperInvariant(), type);

    public void SetAddress(string? aisle, string? rack, string? level, string? bin)
    {
        Aisle = aisle?.Trim();
        Rack = rack?.Trim();
        Level = level?.Trim();
        Bin = bin?.Trim();
    }

    public void SetCapacity(decimal? maxWeight, decimal? maxVolume)
    {
        MaxWeight = maxWeight;
        MaxVolume = maxVolume;
    }

    public void SetFlags(bool isPickable, bool isReceivable, bool isActive)
    {
        IsPickable = isPickable;
        IsReceivable = isReceivable;
        IsActive = isActive;
    }
}

/// <summary>A dock door on a warehouse (inbound/outbound/both).</summary>
public sealed class Dock : AggregateRoot<Guid>, ITenantOwned, IAuditable
{
    private Dock() : base(default!) { Code = null!; Name = null!; } // EF

    private Dock(Guid id, Guid organizationId, Guid warehouseId, string code, string name, DockDirection direction) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        Code = code;
        Name = name;
        Direction = direction;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public string Code { get; private set; }
    public string Name { get; private set; }
    public DockDirection Direction { get; private set; }

    public static Dock Create(Guid organizationId, Guid warehouseId, string code, string name, DockDirection direction) =>
        new(Guid.NewGuid(), organizationId, warehouseId, code.Trim().ToUpperInvariant(), name.Trim(), direction);
}
