using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Replenishment.Domain;

/// <summary>
/// Reorder policy for an item in a warehouse: min/max, safety stock, reorder point and reorder quantity,
/// plus lead time. Drives replenishment/transfer <b>suggestions</b> only — it never creates a purchase
/// order. See ADR-0013.
/// </summary>
public sealed class ReorderRule : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private ReorderRule() : base(default!) { } // EF

    private ReorderRule(Guid id, Guid organizationId, Guid warehouseId, Guid itemId,
        decimal minQty, decimal maxQty, decimal safetyStock, decimal reorderPoint, decimal reorderQty, int leadTimeDays) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ItemId = itemId;
        Set(minQty, maxQty, safetyStock, reorderPoint, reorderQty, leadTimeDays);
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ItemId { get; private set; }
    public decimal MinQty { get; private set; }
    public decimal MaxQty { get; private set; }
    public decimal SafetyStock { get; private set; }
    public decimal ReorderPoint { get; private set; }
    public decimal ReorderQty { get; private set; }
    public int LeadTimeDays { get; private set; }
    public int Version { get; private set; }

    public static ReorderRule Create(Guid organizationId, Guid warehouseId, Guid itemId,
        decimal minQty, decimal maxQty, decimal safetyStock, decimal reorderPoint, decimal reorderQty, int leadTimeDays) =>
        new(Guid.NewGuid(), organizationId, warehouseId, itemId, minQty, maxQty, safetyStock, reorderPoint, reorderQty, leadTimeDays);

    public void Update(decimal minQty, decimal maxQty, decimal safetyStock, decimal reorderPoint, decimal reorderQty, int leadTimeDays) =>
        Set(minQty, maxQty, safetyStock, reorderPoint, reorderQty, leadTimeDays);

    private void Set(decimal minQty, decimal maxQty, decimal safetyStock, decimal reorderPoint, decimal reorderQty, int leadTimeDays)
    {
        MinQty = minQty;
        MaxQty = maxQty;
        SafetyStock = safetyStock;
        ReorderPoint = reorderPoint;
        ReorderQty = reorderQty;
        LeadTimeDays = leadTimeDays;
    }
}
