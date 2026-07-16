using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Outbound.Domain;

/// <summary>A physical package holding picked stock for an order, sealed on pack.</summary>
public sealed class Package : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<PackageContent> _contents = [];

    private Package() : base(default!) { } // EF

    private Package(Guid id, Guid organizationId, Guid issueOrderId, string code) : base(id)
    {
        OrganizationId = organizationId;
        IssueOrderId = issueOrderId;
        Code = code;
        Status = PackageStatus.Open;
    }

    public Guid OrganizationId { get; private set; }
    public Guid IssueOrderId { get; private set; }
    public string Code { get; private set; } = null!;
    public PackageStatus Status { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<PackageContent> Contents => _contents.AsReadOnly();

    public static Package Create(Guid organizationId, Guid issueOrderId, string code) =>
        new(Guid.NewGuid(), organizationId, issueOrderId, code.Trim());

    public void AddContent(Guid itemId, decimal quantity, string? serialNumber) =>
        _contents.Add(new PackageContent(Guid.NewGuid(), Id, itemId, quantity, serialNumber));

    public Result Pack()
    {
        if (Status != PackageStatus.Open)
        {
            return Result.Failure(new Error("outbound.package_not_open", "Only an open package can be packed."));
        }

        if (_contents.Count == 0)
        {
            return Result.Failure(new Error("outbound.package_empty", "A package must have contents before it is packed."));
        }

        Status = PackageStatus.Packed;
        return Result.Success();
    }
}

/// <summary>One item entry inside a package.</summary>
public sealed class PackageContent : Entity<Guid>
{
    private PackageContent() : base(default!) { } // EF

    internal PackageContent(Guid id, Guid packageId, Guid itemId, decimal quantity, string? serialNumber) : base(id)
    {
        PackageId = packageId;
        ItemId = itemId;
        Quantity = quantity;
        SerialNumber = serialNumber?.Trim();
    }

    public Guid PackageId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public string? SerialNumber { get; private set; }
}
