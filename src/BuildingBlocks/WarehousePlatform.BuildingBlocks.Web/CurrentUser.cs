using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.BuildingBlocks.Web;

/// <summary>Resolves <see cref="ICurrentUser"/> from the validated JWT on the current request.</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public string? Subject => Principal?.FindFirstValue("sub");

    public string? Issuer => Principal?.FindFirst("sub")?.Issuer;

    public Guid? OrganizationId =>
        Guid.TryParse(Principal?.FindFirstValue(WarehouseClaims.OrganizationId), out var id) ? id : null;

    public bool IsPlatformAdmin =>
        bool.TryParse(Principal?.FindFirstValue(WarehouseClaims.PlatformAdmin), out var value) && value;

    public IReadOnlySet<string> Permissions =>
        Principal?.FindAll(WarehouseClaims.Permission).Select(c => c.Value).ToHashSet() ?? [];

    public IReadOnlySet<Guid> AccessibleWarehouseIds =>
        Principal?.FindAll(WarehouseClaims.WarehouseAccess)
            .Select(c => Guid.TryParse(c.Value, out var id) ? id : (Guid?)null)
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .ToHashSet() ?? [];

    public string? CorrelationId => accessor.HttpContext?.Items[CorrelationIdMiddleware.ItemKey] as string;

    public bool HasPermission(string permission) => IsPlatformAdmin || Permissions.Contains(permission);

    public bool CanAccessWarehouse(Guid warehouseId) => IsPlatformAdmin || AccessibleWarehouseIds.Contains(warehouseId);
}
