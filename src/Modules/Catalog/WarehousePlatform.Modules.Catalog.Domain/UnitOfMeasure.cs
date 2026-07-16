using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Catalog.Domain;

/// <summary>A unit of measure in the tenant's catalog (e.g. EA, BOX, KG).</summary>
public sealed class UnitOfMeasure : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private UnitOfMeasure() : base(default!) { Code = null!; Name = null!; } // EF

    private UnitOfMeasure(Guid id, Guid organizationId, string code, string name) : base(id)
    {
        OrganizationId = organizationId;
        Code = code;
        Name = name;
    }

    public Guid OrganizationId { get; private set; }
    public string Code { get; private set; }
    public string Name { get; private set; }
    public int Version { get; private set; }

    public static UnitOfMeasure Create(Guid organizationId, string code, string name) =>
        new(Guid.NewGuid(), organizationId, code.Trim().ToUpperInvariant(), name.Trim());

    public void Rename(string name) => Name = name.Trim();
}
