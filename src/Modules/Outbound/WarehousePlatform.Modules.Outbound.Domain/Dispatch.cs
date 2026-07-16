using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Outbound.Domain;

/// <summary>
/// A dispatch/shipment for an issue order: carrier info, the lines issued from the ledger, and a
/// post-dispatch proof of delivery. Posting issues stock; reversal re-credits it. See ADR-0011.
/// </summary>
public sealed class Dispatch : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<DispatchLine> _lines = [];

    private Dispatch() : base(default!) { } // EF

    private Dispatch(Guid id, Guid organizationId, Guid warehouseId, Guid issueOrderId, string? carrier, string? trackingReference) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        IssueOrderId = issueOrderId;
        Carrier = carrier?.Trim();
        TrackingReference = trackingReference?.Trim();
        Status = DispatchStatus.Dispatched;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid IssueOrderId { get; private set; }
    public string? Carrier { get; private set; }
    public string? TrackingReference { get; private set; }
    public DispatchStatus Status { get; private set; }
    public string? PodReceivedBy { get; private set; }
    public DateTimeOffset? PodSignedAtUtc { get; private set; }
    public string? PodNotes { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<DispatchLine> Lines => _lines.AsReadOnly();

    public static Dispatch Create(Guid organizationId, Guid warehouseId, Guid issueOrderId, string? carrier, string? trackingReference) =>
        new(Guid.NewGuid(), organizationId, warehouseId, issueOrderId, carrier, trackingReference);

    public void AddLine(Guid itemId, decimal quantity, string? serialNumber) =>
        _lines.Add(new DispatchLine(Guid.NewGuid(), Id, itemId, quantity, serialNumber));

    public Result CaptureProofOfDelivery(string receivedBy, DateTimeOffset signedAtUtc, string? notes)
    {
        if (Status != DispatchStatus.Dispatched)
        {
            return Result.Failure(new Error("outbound.dispatch_not_dispatched", "Proof of delivery can only be captured for a dispatched shipment."));
        }

        if (string.IsNullOrWhiteSpace(receivedBy))
        {
            return Result.Failure(new Error("outbound.pod_receiver_required", "The receiver's name is required."));
        }

        PodReceivedBy = receivedBy.Trim();
        PodSignedAtUtc = signedAtUtc;
        PodNotes = notes?.Trim();
        return Result.Success();
    }

    public Result MarkReversed()
    {
        if (Status != DispatchStatus.Dispatched)
        {
            return Result.Failure(new Error("outbound.dispatch_not_dispatched", "Only a dispatched shipment can be reversed."));
        }

        Status = DispatchStatus.Reversed;
        return Result.Success();
    }
}

/// <summary>A dispatched line (one per issued allocation); serial set for serial-tracked units.</summary>
public sealed class DispatchLine : Entity<Guid>
{
    private DispatchLine() : base(default!) { } // EF

    internal DispatchLine(Guid id, Guid dispatchId, Guid itemId, decimal quantity, string? serialNumber) : base(id)
    {
        DispatchId = dispatchId;
        ItemId = itemId;
        Quantity = quantity;
        SerialNumber = serialNumber?.Trim();
    }

    public Guid DispatchId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public string? SerialNumber { get; private set; }
}
