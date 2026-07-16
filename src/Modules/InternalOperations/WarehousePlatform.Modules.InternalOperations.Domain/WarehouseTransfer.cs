using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.InternalOperations.Domain;

/// <summary>
/// A multi-step transfer of stock between two warehouses. Lifecycle: Requested → Approved → InTransit
/// (shipped: issued from source) → Received (credited at destination). In-transit is a document state;
/// the in-transit quantity per line = shipped − received. Unreceived remainder on close is a transit
/// loss recorded with a reason. Approver must differ from requester. See ADR-0010.
/// </summary>
public sealed class WarehouseTransfer : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<WarehouseTransferLine> _lines = [];

    private WarehouseTransfer() : base(default!) { } // EF

    private WarehouseTransfer(Guid id, Guid organizationId, Guid sourceWarehouseId, Guid sourceLocationId,
        Guid destinationWarehouseId, Guid destinationLocationId, string requestedBySubject) : base(id)
    {
        OrganizationId = organizationId;
        SourceWarehouseId = sourceWarehouseId;
        SourceLocationId = sourceLocationId;
        DestinationWarehouseId = destinationWarehouseId;
        DestinationLocationId = destinationLocationId;
        RequestedBySubject = requestedBySubject;
        Status = TransferStatus.Requested;
    }

    public Guid OrganizationId { get; private set; }
    public Guid SourceWarehouseId { get; private set; }
    public Guid SourceLocationId { get; private set; }
    public Guid DestinationWarehouseId { get; private set; }
    public Guid DestinationLocationId { get; private set; }
    public TransferStatus Status { get; private set; }
    public string RequestedBySubject { get; private set; } = "system";
    public string? ApprovedBySubject { get; private set; }
    public Guid? TransitLossReasonCodeId { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<WarehouseTransferLine> Lines => _lines.AsReadOnly();

    public static WarehouseTransfer Create(Guid organizationId, Guid sourceWarehouseId, Guid sourceLocationId,
        Guid destinationWarehouseId, Guid destinationLocationId, string requestedBySubject) =>
        new(Guid.NewGuid(), organizationId, sourceWarehouseId, sourceLocationId, destinationWarehouseId, destinationLocationId, requestedBySubject);

    public WarehouseTransferLine AddLine(Guid itemId, decimal quantity, string? lotNumber, string? serialNumber)
    {
        var line = new WarehouseTransferLine(Guid.NewGuid(), Id, itemId, quantity, lotNumber, serialNumber);
        _lines.Add(line);
        return line;
    }

    public Result Approve(string approverSubject)
    {
        if (Status != TransferStatus.Requested)
        {
            return Result.Failure(new Error("internal.transfer_not_requested", "Only a requested transfer can be approved."));
        }

        if (string.Equals(approverSubject, RequestedBySubject, StringComparison.Ordinal))
        {
            return Result.Failure(new Error("internal.sod_violation", "The approver must be different from the requester."));
        }

        ApprovedBySubject = approverSubject;
        Status = TransferStatus.Approved;
        return Result.Success();
    }

    public Result MarkShipped()
    {
        if (Status != TransferStatus.Approved)
        {
            return Result.Failure(new Error("internal.transfer_not_approved", "Only an approved transfer can be shipped."));
        }

        Status = TransferStatus.InTransit;
        return Result.Success();
    }

    /// <summary>Closes the transfer once every line is fully received (or written off).</summary>
    public Result MarkReceived(Guid? transitLossReasonCodeId)
    {
        if (Status != TransferStatus.InTransit)
        {
            return Result.Failure(new Error("internal.transfer_not_in_transit", "Only an in-transit transfer can be received."));
        }

        Status = TransferStatus.Received;
        TransitLossReasonCodeId = transitLossReasonCodeId;
        return Result.Success();
    }

    public Result Cancel()
    {
        if (Status is TransferStatus.InTransit or TransferStatus.Received)
        {
            return Result.Failure(new Error("internal.transfer_not_cancellable", "A shipped transfer cannot be cancelled; reverse it instead."));
        }

        Status = TransferStatus.Cancelled;
        return Result.Success();
    }
}

/// <summary>A transfer line, tracking shipped and received progress. In-transit = Shipped − Received.</summary>
public sealed class WarehouseTransferLine : Entity<Guid>
{
    private WarehouseTransferLine() : base(default!) { } // EF

    internal WarehouseTransferLine(Guid id, Guid warehouseTransferId, Guid itemId, decimal quantity, string? lotNumber, string? serialNumber) : base(id)
    {
        WarehouseTransferId = warehouseTransferId;
        ItemId = itemId;
        Quantity = quantity;
        LotNumber = lotNumber?.Trim();
        SerialNumber = serialNumber?.Trim();
    }

    public Guid WarehouseTransferId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal ShippedQty { get; private set; }
    public decimal ReceivedQty { get; private set; }
    public string? LotNumber { get; private set; }
    public string? SerialNumber { get; private set; }

    public decimal InTransitQty => ShippedQty - ReceivedQty;

    public void RecordShipped() => ShippedQty = Quantity;

    public Result RecordReceived(decimal quantity)
    {
        if (quantity <= 0 || ReceivedQty + quantity > ShippedQty)
        {
            return Result.Failure(new Error("internal.transfer_receive_exceeds_shipped", "Received quantity exceeds the in-transit quantity."));
        }

        ReceivedQty += quantity;
        return Result.Success();
    }
}
