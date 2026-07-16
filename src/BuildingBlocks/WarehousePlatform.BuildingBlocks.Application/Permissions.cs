namespace WarehousePlatform.BuildingBlocks.Application;

/// <summary>
/// The flat permission catalog. Permissions are granular strings; roles bundle them.
/// Endpoints require a specific permission (function-level authorization). Later phases add
/// their own permissions (catalog.*, inventory.* ...) — keep them here so the catalog stays central.
/// </summary>
public static class Permissions
{
    public const string OrganizationsRead = "organizations.read";
    public const string OrganizationsWrite = "organizations.write";
    public const string UsersRead = "users.read";
    public const string UsersWrite = "users.write";
    public const string RolesRead = "roles.read";
    public const string RolesWrite = "roles.write";
    public const string ServiceClientsRead = "service_clients.read";
    public const string ServiceClientsWrite = "service_clients.write";
    public const string WarehouseAccessWrite = "warehouse_access.write";
    public const string AuditRead = "audit.read";

    // Catalog & warehouse topology (PHASE-03).
    public const string CatalogRead = "catalog.read";
    public const string CatalogWrite = "catalog.write";
    public const string CatalogUomWrite = "catalog.uom.write";
    public const string CatalogReasonCodeWrite = "catalog.reasoncode.write";
    public const string CatalogItemTrackingChange = "catalog.item.tracking.change";
    public const string CatalogImport = "catalog.import";
    public const string CatalogExport = "catalog.export";
    public const string WarehouseTopologyRead = "warehouse.topology.read";
    public const string WarehouseTopologyWrite = "warehouse.topology.write";

    // Inventory ledger (PHASE-04).
    public const string InventoryMovementPost = "inventory.movement.post";
    public const string InventoryReservationManage = "inventory.reservation.manage";
    public const string InventoryReversalPost = "inventory.reversal.post";
    public const string InventoryBalanceRead = "inventory.balance.read";
    public const string InventoryLedgerRead = "inventory.ledger.read";
    public const string InventoryReconcile = "inventory.reconcile";
    public const string InventoryRebuild = "inventory.rebuild";

    // Inbound & putaway (PHASE-05).
    public const string InboundExpectedReceiptWrite = "inbound.expectedreceipt.write";
    public const string InboundReceive = "inbound.receive";
    public const string InboundReceiveToleranceOverride = "inbound.receive.tolerance.override";
    public const string InboundPost = "inbound.post";
    public const string InboundReverse = "inbound.reverse";
    public const string InboundPutawayExecute = "inbound.putaway.execute";
    public const string InboundRead = "inbound.read";

    public static IReadOnlyList<string> All { get; } =
    [
        OrganizationsRead, OrganizationsWrite,
        UsersRead, UsersWrite,
        RolesRead, RolesWrite,
        ServiceClientsRead, ServiceClientsWrite,
        WarehouseAccessWrite,
        AuditRead,
        CatalogRead, CatalogWrite, CatalogUomWrite, CatalogReasonCodeWrite,
        CatalogItemTrackingChange, CatalogImport, CatalogExport,
        WarehouseTopologyRead, WarehouseTopologyWrite,
        InventoryMovementPost, InventoryReservationManage, InventoryReversalPost,
        InventoryBalanceRead, InventoryLedgerRead, InventoryReconcile, InventoryRebuild,
        InboundExpectedReceiptWrite, InboundReceive, InboundReceiveToleranceOverride,
        InboundPost, InboundReverse, InboundPutawayExecute, InboundRead,
    ];
}
