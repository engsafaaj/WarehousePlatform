namespace WarehousePlatform.BuildingBlocks.Domain;

/// <summary>
/// Marks an entity that belongs to exactly one tenant (Organization). A single global query
/// filter on <see cref="OrganizationId"/> keeps tenants isolated; the architecture tests assert
/// every persisted tenant entity implements this.
/// </summary>
public interface ITenantOwned
{
    Guid OrganizationId { get; }
}
