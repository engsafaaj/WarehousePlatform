using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Outbound.Domain;

/// <summary>Outstanding demand from an allocation shortfall or a short pick; releasable when stock returns.</summary>
public sealed class Backorder : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private Backorder() : base(default!) { } // EF

    private Backorder(Guid id, Guid organizationId, Guid warehouseId, Guid issueOrderId, Guid issueOrderLineId, Guid itemId, decimal quantity) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        IssueOrderId = issueOrderId;
        IssueOrderLineId = issueOrderLineId;
        ItemId = itemId;
        Quantity = quantity;
        Status = BackorderStatus.Open;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid IssueOrderId { get; private set; }
    public Guid IssueOrderLineId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal Quantity { get; private set; }
    public BackorderStatus Status { get; private set; }
    public int Version { get; private set; }

    public static Backorder Create(Guid organizationId, Guid warehouseId, Guid issueOrderId, Guid issueOrderLineId, Guid itemId, decimal quantity) =>
        new(Guid.NewGuid(), organizationId, warehouseId, issueOrderId, issueOrderLineId, itemId, quantity);

    public Result Release()
    {
        if (Status != BackorderStatus.Open)
        {
            return Result.Failure(new Error("outbound.backorder_not_open", "Only an open backorder can be released."));
        }

        Status = BackorderStatus.Released;
        return Result.Success();
    }
}
