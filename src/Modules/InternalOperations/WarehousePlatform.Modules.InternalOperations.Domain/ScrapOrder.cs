using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.InternalOperations.Domain;

/// <summary>
/// Removes damaged/expired stock with a reason. Above the per-warehouse approval threshold it needs an
/// approver distinct from the requester. Posting issues the stock out through the engine. Reversible.
/// </summary>
public sealed class ScrapOrder : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private ScrapOrder() : base(default!) { } // EF

    private ScrapOrder(Guid id, Guid organizationId, Guid warehouseId, Guid itemId, Guid locationId, decimal quantity,
        string? lotNumber, string? serialNumber, Guid reasonCodeId, string requestedBySubject) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ItemId = itemId;
        LocationId = locationId;
        Quantity = quantity;
        LotNumber = lotNumber?.Trim();
        SerialNumber = serialNumber?.Trim();
        ReasonCodeId = reasonCodeId;
        RequestedBySubject = requestedBySubject;
        Status = ApprovalStatus.Draft;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid LocationId { get; private set; }
    public decimal Quantity { get; private set; }
    public string? LotNumber { get; private set; }
    public string? SerialNumber { get; private set; }
    public Guid ReasonCodeId { get; private set; }
    public ApprovalStatus Status { get; private set; }
    public string RequestedBySubject { get; private set; } = "system";
    public string? ApprovedBySubject { get; private set; }
    public int Version { get; private set; }

    public static ScrapOrder Create(Guid organizationId, Guid warehouseId, Guid itemId, Guid locationId, decimal quantity,
        string? lotNumber, string? serialNumber, Guid reasonCodeId, string requestedBySubject) =>
        new(Guid.NewGuid(), organizationId, warehouseId, itemId, locationId, quantity, lotNumber, serialNumber, reasonCodeId, requestedBySubject);

    public Result Approve(string approverSubject)
    {
        if (Status != ApprovalStatus.Draft)
        {
            return Result.Failure(new Error("internal.scrap_not_draft", "Only a draft scrap order can be approved."));
        }

        if (string.Equals(approverSubject, RequestedBySubject, StringComparison.Ordinal))
        {
            return Result.Failure(new Error("internal.sod_violation", "The approver must be different from the requester."));
        }

        ApprovedBySubject = approverSubject;
        Status = ApprovalStatus.Approved;
        return Result.Success();
    }

    public Result MarkPosted(bool approvalRequired)
    {
        if (approvalRequired && Status != ApprovalStatus.Approved)
        {
            return Result.Failure(new Error("internal.approval_required", "This scrap exceeds the approval threshold and must be approved first."));
        }

        if (Status is not (ApprovalStatus.Draft or ApprovalStatus.Approved))
        {
            return Result.Failure(new Error("internal.scrap_not_postable", "Only a draft or approved scrap order can be posted."));
        }

        Status = ApprovalStatus.Posted;
        return Result.Success();
    }

    public Result MarkReversed()
    {
        if (Status != ApprovalStatus.Posted)
        {
            return Result.Failure(new Error("internal.scrap_not_posted", "Only a posted scrap order can be reversed."));
        }

        Status = ApprovalStatus.Reversed;
        return Result.Success();
    }
}
