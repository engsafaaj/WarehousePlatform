namespace WarehousePlatform.BuildingBlocks.Application;

/// <summary>
/// Ambient tenant for the current request, consumed by the EF global query filter so every
/// query is automatically scoped to one Organization. Platform-admin requests may run unscoped.
/// </summary>
public interface ITenantContext
{
    Guid? OrganizationId { get; }

    bool HasTenant { get; }

    /// <summary>True when the caller may bypass the tenant filter (platform administration).</summary>
    bool IsUnscoped { get; }
}
