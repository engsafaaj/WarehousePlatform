using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Returns.Domain;

/// <summary>An optional return merchandise authorization a customer return can reference.</summary>
public sealed class Rma : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private Rma() : base(default!) { Code = null!; } // EF

    private Rma(Guid id, Guid organizationId, string code, string? customerReference) : base(id)
    {
        OrganizationId = organizationId;
        Code = code;
        CustomerReference = customerReference?.Trim();
        Status = RmaStatus.Open;
    }

    public Guid OrganizationId { get; private set; }
    public string Code { get; private set; }
    public string? CustomerReference { get; private set; }
    public RmaStatus Status { get; private set; }
    public int Version { get; private set; }

    public static Rma Create(Guid organizationId, string code, string? customerReference) =>
        new(Guid.NewGuid(), organizationId, code.Trim().ToUpperInvariant(), customerReference);

    public void Close() => Status = RmaStatus.Closed;
}
