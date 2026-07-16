using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Outbound.Domain;

/// <summary>
/// An outbound issue order (internal consumption / project / department / transfer-shipment). Its lines are
/// allocated (reserving Available stock by removal strategy), picked, packed, staged, then dispatched (which
/// issues stock through the engine). A transfer-shipment order links to a PHASE-06 transfer and does not
/// re-issue stock. See ADR-0011.
/// </summary>
public sealed class IssueOrder : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<IssueOrderLine> _lines = [];

    private IssueOrder() : base(default!) { } // EF

    private IssueOrder(Guid id, Guid organizationId, Guid warehouseId, IssueOrderType type, string? reference, Guid? transferId) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        Type = type;
        Reference = reference?.Trim();
        TransferId = transferId;
        Status = IssueOrderStatus.Draft;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public IssueOrderType Type { get; private set; }
    public string? Reference { get; private set; }

    /// <summary>Set for a transfer-shipment order — the linked PHASE-06 transfer already issues the stock.</summary>
    public Guid? TransferId { get; private set; }
    public IssueOrderStatus Status { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<IssueOrderLine> Lines => _lines.AsReadOnly();

    public bool IsTransferShipment => Type == IssueOrderType.TransferShipment;

    public static IssueOrder Create(Guid organizationId, Guid warehouseId, IssueOrderType type, string? reference, Guid? transferId) =>
        new(Guid.NewGuid(), organizationId, warehouseId, type, reference, transferId);

    public IssueOrderLine AddLine(Guid itemId, decimal quantity, RemovalStrategy removalStrategy)
    {
        var line = new IssueOrderLine(Guid.NewGuid(), Id, itemId, quantity, removalStrategy);
        _lines.Add(line);
        return line;
    }

    public void MarkStatus(IssueOrderStatus status) => Status = status;

    public Result EnsureCanAllocate()
    {
        if (Status != IssueOrderStatus.Draft)
        {
            return Result.Failure(new Error("outbound.order_not_draft", "Only a draft order can be allocated."));
        }

        return Result.Success();
    }

    public Result Cancel()
    {
        if (Status is IssueOrderStatus.Dispatched or IssueOrderStatus.Reversed)
        {
            return Result.Failure(new Error("outbound.order_not_cancellable", "A dispatched order cannot be cancelled; reverse it instead."));
        }

        Status = IssueOrderStatus.Cancelled;
        return Result.Success();
    }
}

/// <summary>A line of an issue order, tracking allocation/pick/ship progress and any substitution.</summary>
public sealed class IssueOrderLine : Entity<Guid>
{
    private IssueOrderLine() : base(default!) { } // EF

    internal IssueOrderLine(Guid id, Guid issueOrderId, Guid itemId, decimal quantity, RemovalStrategy removalStrategy) : base(id)
    {
        IssueOrderId = issueOrderId;
        ItemId = itemId;
        Quantity = quantity;
        RemovalStrategy = removalStrategy;
    }

    public Guid IssueOrderId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public RemovalStrategy RemovalStrategy { get; private set; }
    public decimal AllocatedQty { get; private set; }
    public decimal PickedQty { get; private set; }
    public decimal ShippedQty { get; private set; }
    public Guid? SubstitutedFromItemId { get; private set; }
    public string? SubstituteReason { get; private set; }
    public string? SubstitutedBySubject { get; private set; }

    public void RecordAllocated(decimal quantity) => AllocatedQty += quantity;
    public void RecordPicked(decimal quantity) => PickedQty += quantity;
    public void RecordShipped(decimal quantity) => ShippedQty += quantity;

    /// <summary>Replaces the line's item with a substitute (before allocation). Records who/what/why for audit.</summary>
    public Result Substitute(Guid substituteItemId, string reason, string bySubject)
    {
        if (AllocatedQty > 0)
        {
            return Result.Failure(new Error("outbound.substitute_after_allocation", "Cannot substitute a line that is already allocated."));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure(new Error("outbound.substitute_reason_required", "A substitution reason is required."));
        }

        SubstitutedFromItemId = ItemId;
        SubstituteReason = reason.Trim();
        SubstitutedBySubject = bySubject;
        ItemId = substituteItemId;
        return Result.Success();
    }
}
