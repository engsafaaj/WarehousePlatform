using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.Api.Endpoints;

internal static class MeEndpoints
{
    public static void MapMeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1");

        group.MapGet("/me", async (ICurrentUser user, WarehouseDbContext db, CancellationToken ct) =>
        {
            Guid? localUserId = null;
            if (user.Subject is not null && user.Issuer is not null)
            {
                localUserId = await db.Users
                    .Where(u => u.Subject == user.Subject && u.Issuer == user.Issuer)
                    .Select(u => (Guid?)u.Id)
                    .FirstOrDefaultAsync(ct);
            }

            return Results.Ok(new MeResponse(
                user.Subject,
                user.OrganizationId,
                user.IsPlatformAdmin,
                localUserId,
                [.. user.Permissions.OrderBy(p => p, StringComparer.Ordinal)],
                [.. user.AccessibleWarehouseIds]));
        }).RequireAuthorization();

        group.MapGet("/permissions", (WarehouseDbContext db, CancellationToken ct) =>
            db.Permissions.OrderBy(p => p.Code).Select(p => new PermissionResponse(p.Code, p.Description)).ToListAsync(ct))
            .RequirePermission(Permissions.RolesRead);

        group.MapGet("/audit", async (ICurrentUser user, WarehouseDbContext db, CancellationToken ct) =>
        {
            // audit_log is not ITenantOwned (org is nullable for platform actions); scope it explicitly.
            var query = db.AuditLog.AsQueryable();
            if (!(user.IsPlatformAdmin && user.OrganizationId is null))
            {
                query = query.Where(a => a.OrganizationId == user.OrganizationId);
            }

            var entries = await query
                .OrderByDescending(a => a.OccurredAtUtc)
                .Take(200)
                .Select(a => new AuditResponse(
                    a.Id, a.OrganizationId, a.ActorSubject, a.Action.ToString(),
                    a.EntityType, a.EntityId, a.CorrelationId, a.OccurredAtUtc))
                .ToListAsync(ct);

            return Results.Ok(entries);
        }).RequirePermission(Permissions.AuditRead);
    }
}

internal sealed record MeResponse(
    string? Subject, Guid? OrganizationId, bool IsPlatformAdmin, Guid? UserId,
    string[] Permissions, Guid[] AccessibleWarehouseIds);

internal sealed record PermissionResponse(string Code, string Description);

internal sealed record AuditResponse(
    Guid Id, Guid? OrganizationId, string ActorSubject, string Action,
    string EntityType, string EntityId, string? CorrelationId, DateTimeOffset OccurredAtUtc);
