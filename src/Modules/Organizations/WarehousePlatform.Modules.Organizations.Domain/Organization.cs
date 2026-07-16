using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Organizations.Domain;

/// <summary>A tenant. The isolation boundary for all tenant-owned data.</summary>
public sealed class Organization : AggregateRoot<Guid>, IAuditable, IConcurrencyVersioned
{
    private Organization() : base(default!) { Code = null!; Name = null!; } // EF

    private Organization(Guid id, string code, string name) : base(id)
    {
        Code = code;
        Name = name;
        IsActive = true;
    }

    public string Code { get; private set; }
    public string Name { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static Organization Create(string code, string name) =>
        new(Guid.NewGuid(), code.Trim(), name.Trim());

    public void Rename(string name) => Name = name.Trim();

    public void Deactivate() => IsActive = false;
}
