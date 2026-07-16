namespace WarehousePlatform.BuildingBlocks.Application;

/// <summary>
/// Claim types this platform reads from the validated JWT. An external IdP (Keycloak in dev)
/// is configured to emit these; the resolver never infers tenancy or permissions from anything
/// outside the signed token.
/// </summary>
public static class WarehouseClaims
{
    /// <summary>The tenant (Organization) id the token is scoped to.</summary>
    public const string OrganizationId = "org_id";

    /// <summary>One claim per granted permission string.</summary>
    public const string Permission = "permission";

    /// <summary>Present and "true" for platform administrators (cross-tenant).</summary>
    public const string PlatformAdmin = "platform_admin";

    /// <summary>One claim per warehouse id the user may act within (warehouse-scoped access).</summary>
    public const string WarehouseAccess = "warehouse_access";
}
