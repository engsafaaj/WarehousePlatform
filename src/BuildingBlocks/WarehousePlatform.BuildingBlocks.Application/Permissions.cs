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

    // Internal operations (PHASE-06).
    public const string InternalRead = "internal.read";
    public const string InternalRelocate = "internal.relocate";
    public const string InternalTransferRequest = "internal.transfer.request";
    public const string InternalTransferApprove = "internal.transfer.approve";
    public const string InternalTransferPost = "internal.transfer.post";
    public const string InternalTransferReceive = "internal.transfer.receive";
    public const string InternalAdjustmentCreate = "internal.adjustment.create";
    public const string InternalAdjustmentApprove = "internal.adjustment.approve";
    public const string InternalAdjustmentPost = "internal.adjustment.post";
    public const string InternalScrapCreate = "internal.scrap.create";
    public const string InternalScrapApprove = "internal.scrap.approve";
    public const string InternalScrapPost = "internal.scrap.post";
    public const string InternalCountExecute = "internal.count.execute";
    public const string InternalCountPost = "internal.count.post";
    public const string InternalStockBlock = "internal.stock.block";
    public const string InternalStockUnblock = "internal.stock.unblock";
    public const string InternalStatusChange = "internal.status.change";
    public const string InternalReplenishmentManage = "internal.replenishment.manage";
    public const string InternalReservationManage = "internal.reservation.manage";
    public const string InternalNegativeStockManage = "internal.negativestock.manage";

    // Outbound: picking, packing & shipping (PHASE-07).
    public const string OutboundRead = "outbound.read";
    public const string OutboundIssueOrderWrite = "outbound.issueorder.write";
    public const string OutboundAllocate = "outbound.allocate";
    public const string OutboundPick = "outbound.pick";
    public const string OutboundSubstitute = "outbound.substitute";
    public const string OutboundPack = "outbound.pack";
    public const string OutboundDispatch = "outbound.dispatch";
    public const string OutboundDispatchReverse = "outbound.dispatch.reverse";
    public const string OutboundPodCapture = "outbound.pod.capture";

    // Returns & quality & traceability (PHASE-08).
    public const string ReturnsCreate = "returns.create";
    public const string ReturnsReceive = "returns.receive";
    public const string ReturnsDisposition = "returns.disposition";
    public const string ReturnsReverse = "returns.reverse";
    public const string QualityOrderManage = "quality.order.manage";
    public const string QualityInspect = "quality.inspect";
    public const string QualityDisposition = "quality.disposition";
    public const string QualityRelease = "quality.release";
    public const string QualityRecallSimulate = "quality.recall.simulate";
    public const string QualityTraceRead = "quality.trace.read";

    // Replenishment, reporting & integrations (PHASE-09).
    public const string ReplenishmentRulesWrite = "replenishment.rules.write";
    public const string ReplenishmentSuggestionsRead = "replenishment.suggestions.read";
    public const string ReportingRead = "reporting.read";
    public const string ReportingExport = "reporting.export";
    public const string IntegrationsWebhookManage = "integrations.webhook.manage";
    public const string IntegrationsImport = "integrations.import";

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
        InternalRead, InternalRelocate,
        InternalTransferRequest, InternalTransferApprove, InternalTransferPost, InternalTransferReceive,
        InternalAdjustmentCreate, InternalAdjustmentApprove, InternalAdjustmentPost,
        InternalScrapCreate, InternalScrapApprove, InternalScrapPost,
        InternalCountExecute, InternalCountPost,
        InternalStockBlock, InternalStockUnblock, InternalStatusChange,
        InternalReplenishmentManage, InternalReservationManage, InternalNegativeStockManage,
        OutboundRead, OutboundIssueOrderWrite, OutboundAllocate, OutboundPick, OutboundSubstitute,
        OutboundPack, OutboundDispatch, OutboundDispatchReverse, OutboundPodCapture,
        ReturnsCreate, ReturnsReceive, ReturnsDisposition, ReturnsReverse,
        QualityOrderManage, QualityInspect, QualityDisposition, QualityRelease,
        QualityRecallSimulate, QualityTraceRead,
        ReplenishmentRulesWrite, ReplenishmentSuggestionsRead, ReportingRead, ReportingExport,
        IntegrationsWebhookManage, IntegrationsImport,
    ];
}
