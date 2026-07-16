using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Returns.Domain;

/// <summary>
/// A return of stock into the warehouse: customer (against a dispatch), internal, or supplier. Received
/// stock enters Quarantined pending inspection; a per-line disposition decides its final state. Every stock
/// change posts through the movement engine; correction is by reversal (trace chain preserved). See ADR-0012.
/// </summary>
public sealed class ReturnOrder : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<ReturnLine> _lines = [];

    private ReturnOrder() : base(default!) { } // EF

    private ReturnOrder(Guid id, Guid organizationId, Guid warehouseId, ReturnType type, Guid returnLocationId,
        Guid? dispatchId, Guid? rmaId, string? reason) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        Type = type;
        ReturnLocationId = returnLocationId;
        DispatchId = dispatchId;
        RmaId = rmaId;
        Reason = reason?.Trim();
        Status = ReturnStatus.Draft;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public ReturnType Type { get; private set; }

    /// <summary>Where returned stock lands physically on receipt (a returns/inspection location).</summary>
    public Guid ReturnLocationId { get; private set; }
    public Guid? DispatchId { get; private set; }
    public Guid? RmaId { get; private set; }
    public string? Reason { get; private set; }
    public ReturnStatus Status { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<ReturnLine> Lines => _lines.AsReadOnly();

    public static ReturnOrder Create(Guid organizationId, Guid warehouseId, ReturnType type, Guid returnLocationId, Guid? dispatchId, Guid? rmaId, string? reason) =>
        new(Guid.NewGuid(), organizationId, warehouseId, type, returnLocationId, dispatchId, rmaId, reason);

    public ReturnLine AddLine(Guid itemId, decimal quantity, string? lotNumber, DateOnly? lotExpiry, string? serialNumber) =>
        AddLineInternal(new ReturnLine(Guid.NewGuid(), Id, itemId, quantity, lotNumber, lotExpiry, serialNumber));

    private ReturnLine AddLineInternal(ReturnLine line)
    {
        _lines.Add(line);
        return line;
    }

    public Result MarkReceived()
    {
        if (Status != ReturnStatus.Draft)
        {
            return Result.Failure(new Error("returns.not_draft", "Only a draft return can be received."));
        }

        Status = ReturnStatus.Received;
        return Result.Success();
    }

    public Result MarkDispositioned()
    {
        if (Status != ReturnStatus.Received)
        {
            return Result.Failure(new Error("returns.not_received", "Only a received return can be dispositioned."));
        }

        Status = ReturnStatus.Dispositioned;
        return Result.Success();
    }

    public Result MarkReversed()
    {
        if (Status is not (ReturnStatus.Received or ReturnStatus.Dispositioned))
        {
            return Result.Failure(new Error("returns.not_reversible", "Only a received or dispositioned return can be reversed."));
        }

        Status = ReturnStatus.Reversed;
        return Result.Success();
    }
}

/// <summary>A returned line with tracking capture and its inspection disposition.</summary>
public sealed class ReturnLine : Entity<Guid>
{
    private ReturnLine() : base(default!) { } // EF

    internal ReturnLine(Guid id, Guid returnOrderId, Guid itemId, decimal quantity, string? lotNumber, DateOnly? lotExpiry, string? serialNumber) : base(id)
    {
        ReturnOrderId = returnOrderId;
        ItemId = itemId;
        Quantity = quantity;
        LotNumber = lotNumber?.Trim();
        LotExpiry = lotExpiry;
        SerialNumber = serialNumber?.Trim();
    }

    public Guid ReturnOrderId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public string? LotNumber { get; private set; }
    public DateOnly? LotExpiry { get; private set; }
    public string? SerialNumber { get; private set; }
    public DispositionType? Disposition { get; private set; }

    public void SetDisposition(DispositionType disposition) => Disposition = disposition;
}
