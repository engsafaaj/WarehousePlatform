using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Inbound.Domain;

/// <summary>
/// A goods receipt: the act of receiving stock (against an expected receipt or blind). Posted atomically
/// and idempotently to the ledger; once posted, corrected only by reversal.
/// </summary>
public sealed class GoodsReceipt : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<GoodsReceiptLine> _lines = [];

    private GoodsReceipt() : base(default!) { } // EF

    private GoodsReceipt(Guid id, Guid organizationId, Guid warehouseId, Guid? expectedReceiptId, Guid receivingLocationId) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ExpectedReceiptId = expectedReceiptId;
        ReceivingLocationId = receivingLocationId;
        Status = GoodsReceiptStatus.Draft;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid? ExpectedReceiptId { get; private set; }

    /// <summary>Where stock physically lands on receipt (a dock/receiving location) before putaway.</summary>
    public Guid ReceivingLocationId { get; private set; }
    public GoodsReceiptStatus Status { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<GoodsReceiptLine> Lines => _lines.AsReadOnly();

    public bool IsBlind => ExpectedReceiptId is null;

    public static GoodsReceipt Create(Guid organizationId, Guid warehouseId, Guid? expectedReceiptId, Guid receivingLocationId) =>
        new(Guid.NewGuid(), organizationId, warehouseId, expectedReceiptId, receivingLocationId);

    public GoodsReceiptLine AddLine(Guid itemId, decimal quantity, string? lotNumber, DateOnly? lotExpiry, string? serialNumber, bool toInspection, Guid? expectedReceiptLineId, Guid? reasonCodeId)
    {
        var line = new GoodsReceiptLine(Guid.NewGuid(), Id, itemId, quantity, lotNumber, lotExpiry, serialNumber, toInspection, expectedReceiptLineId, reasonCodeId);
        _lines.Add(line);
        return line;
    }

    public Result MarkPosted()
    {
        if (Status != GoodsReceiptStatus.Draft)
        {
            return Result.Failure(new Error("inbound.receipt_not_draft", "Only a draft receipt can be posted."));
        }

        Status = GoodsReceiptStatus.Posted;
        return Result.Success();
    }

    public Result MarkReversed()
    {
        if (Status != GoodsReceiptStatus.Posted)
        {
            return Result.Failure(new Error("inbound.receipt_not_posted", "Only a posted receipt can be reversed."));
        }

        Status = GoodsReceiptStatus.Reversed;
        return Result.Success();
    }
}

/// <summary>A received line: quantity, tracking capture, target location, and optional inspection routing.</summary>
public sealed class GoodsReceiptLine : Entity<Guid>
{
    private GoodsReceiptLine() : base(default!) { } // EF

    internal GoodsReceiptLine(Guid id, Guid goodsReceiptId, Guid itemId, decimal quantity, string? lotNumber, DateOnly? lotExpiry, string? serialNumber, bool toInspection, Guid? expectedReceiptLineId, Guid? reasonCodeId) : base(id)
    {
        GoodsReceiptId = goodsReceiptId;
        ItemId = itemId;
        Quantity = quantity;
        LotNumber = lotNumber?.Trim();
        LotExpiry = lotExpiry;
        SerialNumber = serialNumber?.Trim();
        ToInspection = toInspection;
        ExpectedReceiptLineId = expectedReceiptLineId;
        ReasonCodeId = reasonCodeId;
    }

    public Guid GoodsReceiptId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public string? LotNumber { get; private set; }
    public DateOnly? LotExpiry { get; private set; }
    public string? SerialNumber { get; private set; }

    /// <summary>When true, received stock is routed to Quarantined (inspection) instead of Available.</summary>
    public bool ToInspection { get; private set; }
    public Guid? ExpectedReceiptLineId { get; private set; }
    public Guid? ReasonCodeId { get; private set; }
}
