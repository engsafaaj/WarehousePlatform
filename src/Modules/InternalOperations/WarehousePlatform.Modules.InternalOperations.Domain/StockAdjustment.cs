using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.InternalOperations.Domain;

/// <summary>
/// An inventory adjustment document (increase/decrease with a reason). Lines each carry a signed delta.
/// Above a per-warehouse quantity threshold it requires an approver distinct from the requester
/// (segregation of duties). Posting applies an <c>Adjust</c> movement per line through the engine.
/// </summary>
public sealed class StockAdjustment : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<StockAdjustmentLine> _lines = [];

    private StockAdjustment() : base(default!) { } // EF

    private StockAdjustment(Guid id, Guid organizationId, Guid warehouseId, Guid? reasonCodeId, string requestedBySubject) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ReasonCodeId = reasonCodeId;
        RequestedBySubject = requestedBySubject;
        Status = ApprovalStatus.Draft;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid? ReasonCodeId { get; private set; }
    public ApprovalStatus Status { get; private set; }
    public string RequestedBySubject { get; private set; } = "system";
    public string? ApprovedBySubject { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<StockAdjustmentLine> Lines => _lines.AsReadOnly();

    /// <summary>Total absolute quantity moved, used to decide whether approval is required.</summary>
    public decimal TotalAbsoluteQuantity => _lines.Sum(l => Math.Abs(l.Delta));

    public static StockAdjustment Create(Guid organizationId, Guid warehouseId, Guid? reasonCodeId, string requestedBySubject) =>
        new(Guid.NewGuid(), organizationId, warehouseId, reasonCodeId, requestedBySubject);

    public StockAdjustmentLine AddLine(Guid itemId, Guid locationId, string? lotNumber, string? serialNumber, decimal delta)
    {
        var line = new StockAdjustmentLine(Guid.NewGuid(), Id, itemId, locationId, lotNumber, serialNumber, delta);
        _lines.Add(line);
        return line;
    }

    public Result Approve(string approverSubject)
    {
        if (Status != ApprovalStatus.Draft)
        {
            return Result.Failure(new Error("internal.adjustment_not_draft", "Only a draft adjustment can be approved."));
        }

        if (string.Equals(approverSubject, RequestedBySubject, StringComparison.Ordinal))
        {
            return Result.Failure(new Error("internal.sod_violation", "The approver must be different from the requester."));
        }

        ApprovedBySubject = approverSubject;
        Status = ApprovalStatus.Approved;
        return Result.Success();
    }

    /// <summary>Confirms the document may post given whether approval was required.</summary>
    public Result MarkPosted(bool approvalRequired)
    {
        if (approvalRequired && Status != ApprovalStatus.Approved)
        {
            return Result.Failure(new Error("internal.approval_required", "This adjustment exceeds the approval threshold and must be approved first."));
        }

        if (Status is not (ApprovalStatus.Draft or ApprovalStatus.Approved))
        {
            return Result.Failure(new Error("internal.adjustment_not_postable", "Only a draft or approved adjustment can be posted."));
        }

        Status = ApprovalStatus.Posted;
        return Result.Success();
    }

    public Result MarkReversed()
    {
        if (Status != ApprovalStatus.Posted)
        {
            return Result.Failure(new Error("internal.adjustment_not_posted", "Only a posted adjustment can be reversed."));
        }

        Status = ApprovalStatus.Reversed;
        return Result.Success();
    }
}

/// <summary>A single-location adjustment line carrying a signed delta (positive = increase).</summary>
public sealed class StockAdjustmentLine : Entity<Guid>
{
    private StockAdjustmentLine() : base(default!) { } // EF

    internal StockAdjustmentLine(Guid id, Guid stockAdjustmentId, Guid itemId, Guid locationId, string? lotNumber, string? serialNumber, decimal delta) : base(id)
    {
        StockAdjustmentId = stockAdjustmentId;
        ItemId = itemId;
        LocationId = locationId;
        LotNumber = lotNumber?.Trim();
        SerialNumber = serialNumber?.Trim();
        Delta = delta;
    }

    public Guid StockAdjustmentId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid LocationId { get; private set; }
    public string? LotNumber { get; private set; }
    public string? SerialNumber { get; private set; }

    /// <summary>Signed change to on-hand: positive increases, negative decreases.</summary>
    public decimal Delta { get; private set; }
}
