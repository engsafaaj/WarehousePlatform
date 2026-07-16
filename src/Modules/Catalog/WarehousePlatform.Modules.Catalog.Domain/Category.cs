using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Catalog.Domain;

/// <summary>An item category node. Categories form a tree (cycles rejected at the application layer).</summary>
public sealed class Category : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private Category() : base(default!) { Name = null!; } // EF

    private Category(Guid id, Guid organizationId, string name, Guid? parentId) : base(id)
    {
        OrganizationId = organizationId;
        Name = name;
        ParentId = parentId;
        IsActive = true;
    }

    public Guid OrganizationId { get; private set; }
    public string Name { get; private set; }
    public Guid? ParentId { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static Category Create(Guid organizationId, string name, Guid? parentId) =>
        new(Guid.NewGuid(), organizationId, name.Trim(), parentId);

    public void Update(string name, Guid? parentId)
    {
        Name = name.Trim();
        ParentId = parentId;
    }

    public void Deactivate() => IsActive = false;
}
