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

    public static IReadOnlyList<string> All { get; } =
    [
        OrganizationsRead, OrganizationsWrite,
        UsersRead, UsersWrite,
        RolesRead, RolesWrite,
        ServiceClientsRead, ServiceClientsWrite,
        WarehouseAccessWrite,
        AuditRead,
    ];
}
