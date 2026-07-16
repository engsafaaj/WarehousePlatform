using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Inbound.Domain;

/// <summary>A planned inbound receipt (e.g. a PO receipt expectation) with lines and tolerances.</summary>
public sealed class ExpectedReceipt : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<ExpectedReceiptLine> _lines = [];

    private ExpectedReceipt() : base(default!) { } // EF

    private ExpectedReceipt(Guid id, Guid organizationId, Guid warehouseId, string? supplierRef) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        SupplierRef = supplierRef;
        Status = ExpectedReceiptStatus.Open;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public string? SupplierRef { get; private set; }
    public ExpectedReceiptStatus Status { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<ExpectedReceiptLine> Lines => _lines.AsReadOnly();

    public static ExpectedReceipt Create(Guid organizationId, Guid warehouseId, string? supplierRef) =>
        new(Guid.NewGuid(), organizationId, warehouseId, supplierRef?.Trim());

    public ExpectedReceiptLine AddLine(Guid itemId, decimal expectedQty, decimal underTolerance, decimal overTolerance)
    {
        var line = new ExpectedReceiptLine(Guid.NewGuid(), Id, itemId, expectedQty, underTolerance, overTolerance);
        _lines.Add(line);
        return line;
    }

    public void Close() => Status = ExpectedReceiptStatus.Closed;
}

/// <summary>A line of an expected receipt, tracking received progress and tolerance.</summary>
public sealed class ExpectedReceiptLine : Entity<Guid>
{
    private ExpectedReceiptLine() : base(default!) { } // EF

    internal ExpectedReceiptLine(Guid id, Guid expectedReceiptId, Guid itemId, decimal expectedQty, decimal underTolerance, decimal overTolerance) : base(id)
    {
        ExpectedReceiptId = expectedReceiptId;
        ItemId = itemId;
        ExpectedQty = expectedQty;
        UnderTolerance = underTolerance;
        OverTolerance = overTolerance;
    }

    public Guid ExpectedReceiptId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal ExpectedQty { get; private set; }
    public decimal ReceivedQty { get; private set; }
    public decimal UnderTolerance { get; private set; }
    public decimal OverTolerance { get; private set; }
    public bool IsClosed { get; private set; }

    /// <summary>True when <paramref name="totalReceived"/> is within the configured tolerance band.</summary>
    public bool IsWithinTolerance(decimal totalReceived) =>
        totalReceived >= ExpectedQty * (1 - UnderTolerance) && totalReceived <= ExpectedQty * (1 + OverTolerance);

    public void RecordReceived(decimal quantity) => ReceivedQty += quantity;

    public void Close() => IsClosed = true;
}
