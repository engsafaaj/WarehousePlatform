using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Warehouses.Domain;

/// <summary>A physical warehouse within the tenant. Root of the location topology.</summary>
public sealed class Warehouse : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private Warehouse() : base(default!) { Code = null!; Name = null!; } // EF

    private Warehouse(Guid id, Guid organizationId, string code, string name) : base(id)
    {
        OrganizationId = organizationId;
        Code = code;
        Name = name;
        IsActive = true;
    }

    public Guid OrganizationId { get; private set; }
    public string Code { get; private set; }
    public string Name { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static Warehouse Create(Guid organizationId, string code, string name) =>
        new(Guid.NewGuid(), organizationId, code.Trim().ToUpperInvariant(), name.Trim());

    public void Update(string name, bool isActive)
    {
        Name = name.Trim();
        IsActive = isActive;
    }
}

/// <summary>A zone within a warehouse (optional grouping above locations).</summary>
public sealed class Zone : AggregateRoot<Guid>, ITenantOwned, IAuditable
{
    private Zone() : base(default!) { Code = null!; Name = null!; } // EF

    private Zone(Guid id, Guid organizationId, Guid warehouseId, string code, string name) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        Code = code;
        Name = name;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public string Code { get; private set; }
    public string Name { get; private set; }

    public static Zone Create(Guid organizationId, Guid warehouseId, string code, string name) =>
        new(Guid.NewGuid(), organizationId, warehouseId, code.Trim().ToUpperInvariant(), name.Trim());
}
