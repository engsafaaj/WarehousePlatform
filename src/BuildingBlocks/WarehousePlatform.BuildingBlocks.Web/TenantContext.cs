using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.BuildingBlocks.Web;

/// <summary>
/// Derives the ambient tenant from the authenticated principal. A platform admin with no selected
/// organization runs unscoped (cross-tenant); everyone else is scoped to their token's organization.
/// </summary>
public sealed class TenantContext(ICurrentUser currentUser) : ITenantContext
{
    public Guid? OrganizationId => currentUser.OrganizationId;

    public bool HasTenant => currentUser.OrganizationId is not null;

    public bool IsUnscoped => currentUser.IsPlatformAdmin && currentUser.OrganizationId is null;
}
