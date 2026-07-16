using System.Text.Json;
using Microsoft.Kiota.Abstractions.Serialization;

namespace WarehousePlatform.Sdk.Client;

/// <summary>
/// UI view-models for the API's read endpoints. The API endpoints return anonymous shapes (no
/// declared OpenAPI response schema yet — see docs/CLIENTS.md "API findings"), so Kiota types those
/// GETs as <see cref="Stream"/>. These records are display-only projections of the JSON — they hold
/// NO business logic; the server remains the single source of truth.
/// </summary>
public static class ApiReads
{
    private static readonly JsonSerializerOptions Opts = new(JsonSerializerDefaults.Web);

    /// <summary>Deserialize a Kiota GET stream into a view-model. Returns default on a null/empty stream.</summary>
    public static async Task<T?> ReadAsync<T>(Stream? stream, CancellationToken ct = default)
    {
        if (stream is null) return default;
        await using (stream)
            return await JsonSerializer.DeserializeAsync<T>(stream, Opts, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Render an <see cref="UntypedNode"/> numeric for display. The API's decimal quantity fields
    /// come through untyped (an OpenAPI/Kiota mapping gap — see docs/CLIENTS.md), so unwrap the
    /// common scalar cases for the UI. Display only.
    /// </summary>
    public static string Show(UntypedNode? node) => node switch
    {
        null => "",
        UntypedDouble d => d.GetValue().ToString(),
        UntypedFloat f => f.GetValue().ToString(),
        UntypedLong l => l.GetValue().ToString(),
        UntypedInteger i => i.GetValue().ToString(),
        UntypedBoolean b => b.GetValue().ToString(),
        UntypedString s => s.GetValue() ?? "",
        _ => node.ToString() ?? ""
    };
}

/// <summary>Result of <c>GET /api/v1/me</c> — the caller's identity, permissions and warehouse scope.</summary>
public sealed record MeInfo(
    string? Subject,
    Guid? OrganizationId,
    bool IsPlatformAdmin,
    Guid? UserId,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<Guid> AccessibleWarehouseIds)
{
    public bool Can(string permission) => Permissions.Contains(permission);
}

// Note: items / balances / warehouses come back as GENERATED typed models
// (ItemListResponse / BalanceSnapshot / WarehouseResponse) — the clients use those directly.
// Only /me and /dashboard/summary lack a declared response schema, so they need the DTOs below.

/// <summary>Result of <c>GET /api/v1/dashboard/summary</c>.</summary>
public sealed record DashboardInfo(
    decimal TotalOnHand, decimal Quarantined, decimal Blocked, int LedgerEntries, int BelowMinItems);

/// <summary>Minimal shape for reading the <c>id</c> out of a create response (e.g. a new receipt).</summary>
public sealed record CreatedRef(Guid Id);
