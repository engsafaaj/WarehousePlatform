using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Catalog.Domain;

/// <summary>A typed reason code (movement/adjustment/scrap/return...). Deactivated, never deleted once used.</summary>
public sealed class ReasonCode : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private ReasonCode() : base(default!) { Code = null!; Name = null!; } // EF

    private ReasonCode(Guid id, Guid organizationId, string code, string name, ReasonCodeType type) : base(id)
    {
        OrganizationId = organizationId;
        Code = code;
        Name = name;
        Type = type;
        IsActive = true;
    }

    public Guid OrganizationId { get; private set; }
    public string Code { get; private set; }
    public string Name { get; private set; }
    public ReasonCodeType Type { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static ReasonCode Create(Guid organizationId, string code, string name, ReasonCodeType type) =>
        new(Guid.NewGuid(), organizationId, code.Trim().ToUpperInvariant(), name.Trim(), type);

    public void Deactivate() => IsActive = false;
}
