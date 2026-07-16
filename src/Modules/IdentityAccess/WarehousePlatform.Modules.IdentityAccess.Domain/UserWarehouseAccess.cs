using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.IdentityAccess.Domain;

/// <summary>
/// Grants a user access to one warehouse (warehouse-scoped authorization). Warehouse entities
/// arrive in PHASE-03; here the id is stored as-is. Keyed by (UserId, WarehouseId).
/// </summary>
public sealed class UserWarehouseAccess : ITenantOwned, IAuditable
{
    private UserWarehouseAccess() { } // EF

    public UserWarehouseAccess(Guid organizationId, Guid userId, Guid warehouseId)
    {
        OrganizationId = organizationId;
        UserId = userId;
        WarehouseId = warehouseId;
    }

    public Guid OrganizationId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid WarehouseId { get; private set; }
}
