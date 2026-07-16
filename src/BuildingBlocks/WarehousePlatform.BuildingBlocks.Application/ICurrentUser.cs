namespace WarehousePlatform.BuildingBlocks.Application;

/// <summary>
/// The authenticated principal for the current request, resolved from the validated JWT.
/// The single source of truth for authorization decisions — never trust ids from the request body.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>External OIDC subject (<c>sub</c>).</summary>
    string? Subject { get; }

    /// <summary>External OIDC issuer (<c>iss</c>).</summary>
    string? Issuer { get; }

    /// <summary>The tenant this request acts within, taken from the token — never from the body.</summary>
    Guid? OrganizationId { get; }

    bool IsPlatformAdmin { get; }

    IReadOnlySet<string> Permissions { get; }

    IReadOnlySet<Guid> AccessibleWarehouseIds { get; }

    /// <summary>Correlation id for the current request, used to tie audit entries to a request.</summary>
    string? CorrelationId { get; }

    bool HasPermission(string permission);

    bool CanAccessWarehouse(Guid warehouseId);
}
