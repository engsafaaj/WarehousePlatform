namespace WarehousePlatform.BuildingBlocks.Application;

/// <summary>
/// The default per-organization roles seeded on startup (idempotent). The full 14-role matrix in
/// docs/PERMISSIONS_MATRIX.md is layered on as later phases add their permissions; these four are
/// the security foundation. Platform Administrator is not an org role — it is a token claim.
/// </summary>
public static class DefaultRoles
{
    public const string OrganizationAdministrator = "Organization Administrator";
    public const string WarehouseManager = "Warehouse Manager";
    public const string Operator = "Operator";
    public const string Viewer = "Viewer";

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Definitions { get; } =
        new Dictionary<string, IReadOnlyList<string>>
        {
            [OrganizationAdministrator] = Permissions.All,
            [WarehouseManager] =
            [
                Permissions.OrganizationsRead, Permissions.UsersRead, Permissions.RolesRead,
                Permissions.WarehouseAccessWrite, Permissions.AuditRead,
                Permissions.CatalogRead, Permissions.CatalogWrite, Permissions.CatalogUomWrite,
                Permissions.CatalogReasonCodeWrite, Permissions.CatalogImport, Permissions.CatalogExport,
                Permissions.WarehouseTopologyRead, Permissions.WarehouseTopologyWrite,
                Permissions.InventoryMovementPost, Permissions.InventoryReservationManage,
                Permissions.InventoryReversalPost, Permissions.InventoryBalanceRead,
                Permissions.InventoryLedgerRead, Permissions.InventoryReconcile,
                Permissions.InboundExpectedReceiptWrite, Permissions.InboundReceive,
                Permissions.InboundReceiveToleranceOverride, Permissions.InboundPost,
                Permissions.InboundReverse, Permissions.InboundPutawayExecute, Permissions.InboundRead,
            ],
            [Operator] =
            [
                Permissions.OrganizationsRead, Permissions.UsersRead,
                Permissions.CatalogRead, Permissions.WarehouseTopologyRead,
                Permissions.InventoryMovementPost, Permissions.InventoryReservationManage,
                Permissions.InventoryBalanceRead, Permissions.InventoryLedgerRead,
                Permissions.InboundReceive, Permissions.InboundPost,
                Permissions.InboundPutawayExecute, Permissions.InboundRead,
            ],
            [Viewer] =
            [
                Permissions.OrganizationsRead, Permissions.UsersRead, Permissions.RolesRead,
                Permissions.AuditRead, Permissions.CatalogRead, Permissions.WarehouseTopologyRead,
                Permissions.InventoryBalanceRead, Permissions.InventoryLedgerRead,
            ],
        };
}
