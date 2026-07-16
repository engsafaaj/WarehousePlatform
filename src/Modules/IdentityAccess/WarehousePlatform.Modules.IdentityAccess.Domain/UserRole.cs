using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.IdentityAccess.Domain;

/// <summary>Join row assigning a role to a user, scoped to the tenant. Keyed by (UserId, RoleId).</summary>
public sealed class UserRole : ITenantOwned, IAuditable
{
    private UserRole() { } // EF

    public UserRole(Guid organizationId, Guid userId, Guid roleId)
    {
        OrganizationId = organizationId;
        UserId = userId;
        RoleId = roleId;
    }

    public Guid OrganizationId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid RoleId { get; private set; }
}
