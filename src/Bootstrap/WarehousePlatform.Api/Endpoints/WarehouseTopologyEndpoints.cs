using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.Warehouses.Domain;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.Api.Endpoints;

internal static class WarehouseTopologyEndpoints
{
    public static void MapWarehouseTopologyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/warehouses");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.Warehouses.OrderBy(w => w.Code)
                .Select(w => new WarehouseResponse(w.Id, w.Code, w.Name, w.IsActive)).ToListAsync(ct))
            .RequirePermission(Permissions.WarehouseTopologyRead);

        group.MapPost("/", async (CreateWarehouseRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            var code = request.Code.Trim().ToUpperInvariant();
            if (await db.Warehouses.AnyAsync(w => w.Code == code, ct))
            {
                return CatalogHelpers.Conflict("warehouse.code_conflict", "A warehouse with this code already exists.");
            }

            var warehouse = Warehouse.Create(org, request.Code, request.Name);
            db.Warehouses.Add(warehouse);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/warehouses/{warehouse.Id}",
                new WarehouseResponse(warehouse.Id, warehouse.Code, warehouse.Name, warehouse.IsActive));
        }).RequirePermission(Permissions.WarehouseTopologyWrite);

        // Zones
        group.MapGet("/{warehouseId:guid}/zones", (Guid warehouseId, WarehouseDbContext db, CancellationToken ct) =>
            db.Zones.Where(z => z.WarehouseId == warehouseId).OrderBy(z => z.Code)
                .Select(z => new ZoneResponse(z.Id, z.Code, z.Name)).ToListAsync(ct))
            .RequirePermission(Permissions.WarehouseTopologyRead);

        group.MapPost("/{warehouseId:guid}/zones", async (Guid warehouseId, CreateZoneRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            var scope = await GuardTopologyWriteAsync(warehouseId, current, db, ct);
            if (scope is not null)
            {
                return scope;
            }

            var code = request.Code.Trim().ToUpperInvariant();
            if (await db.Zones.AnyAsync(z => z.WarehouseId == warehouseId && z.Code == code, ct))
            {
                return CatalogHelpers.Conflict("zone.code_conflict", "A zone with this code already exists in the warehouse.");
            }

            var zone = Zone.Create(current.OrganizationId!.Value, warehouseId, request.Code, request.Name);
            db.Zones.Add(zone);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/warehouses/{warehouseId}/zones/{zone.Id}", new ZoneResponse(zone.Id, zone.Code, zone.Name));
        }).RequirePermission(Permissions.WarehouseTopologyWrite);

        // Locations
        group.MapGet("/{warehouseId:guid}/locations", (Guid warehouseId, LocationType? type, WarehouseDbContext db, CancellationToken ct) =>
        {
            var query = db.Locations.Where(l => l.WarehouseId == warehouseId);
            if (type is { } t)
            {
                query = query.Where(l => l.Type == t);
            }

            return query.OrderBy(l => l.Code)
                .Select(l => new LocationResponse(l.Id, l.Code, l.Type.ToString(), l.ZoneId, l.IsPickable, l.IsReceivable, l.IsActive))
                .ToListAsync(ct);
        }).RequirePermission(Permissions.WarehouseTopologyRead);

        group.MapPost("/{warehouseId:guid}/locations", async (Guid warehouseId, CreateLocationRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            var scope = await GuardTopologyWriteAsync(warehouseId, current, db, ct);
            if (scope is not null)
            {
                return scope;
            }

            var code = request.Code.Trim().ToUpperInvariant();
            if (await db.Locations.AnyAsync(l => l.WarehouseId == warehouseId && l.Code == code, ct))
            {
                return CatalogHelpers.Conflict("location.code_conflict", "A location with this code already exists in the warehouse.");
            }

            if (request.ZoneId is { } zoneId && !await db.Zones.AnyAsync(z => z.Id == zoneId && z.WarehouseId == warehouseId, ct))
            {
                return CatalogHelpers.BadRequest("location.zone_not_found", "Zone not found in the warehouse.");
            }

            var location = Location.Create(current.OrganizationId!.Value, warehouseId, request.ZoneId, request.Code, request.Type);
            location.SetAddress(request.Aisle, request.Rack, request.Level, request.Bin);
            location.SetCapacity(request.MaxWeight, request.MaxVolume);
            db.Locations.Add(location);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/warehouses/{warehouseId}/locations/{location.Id}",
                new LocationResponse(location.Id, location.Code, location.Type.ToString(), location.ZoneId, location.IsPickable, location.IsReceivable, location.IsActive));
        }).RequirePermission(Permissions.WarehouseTopologyWrite);

        // Docks
        group.MapGet("/{warehouseId:guid}/docks", (Guid warehouseId, WarehouseDbContext db, CancellationToken ct) =>
            db.Docks.Where(d => d.WarehouseId == warehouseId).OrderBy(d => d.Code)
                .Select(d => new DockResponse(d.Id, d.Code, d.Name, d.Direction.ToString())).ToListAsync(ct))
            .RequirePermission(Permissions.WarehouseTopologyRead);

        group.MapPost("/{warehouseId:guid}/docks", async (Guid warehouseId, CreateDockRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            var scope = await GuardTopologyWriteAsync(warehouseId, current, db, ct);
            if (scope is not null)
            {
                return scope;
            }

            var code = request.Code.Trim().ToUpperInvariant();
            if (await db.Docks.AnyAsync(d => d.WarehouseId == warehouseId && d.Code == code, ct))
            {
                return CatalogHelpers.Conflict("dock.code_conflict", "A dock with this code already exists in the warehouse.");
            }

            var dock = Dock.Create(current.OrganizationId!.Value, warehouseId, request.Code, request.Name, request.Direction);
            db.Docks.Add(dock);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/warehouses/{warehouseId}/docks/{dock.Id}", new DockResponse(dock.Id, dock.Code, dock.Name, dock.Direction.ToString()));
        }).RequirePermission(Permissions.WarehouseTopologyWrite);
    }

    /// <summary>Nested topology writes require warehouse-scoped access (or platform admin), and the warehouse must exist.</summary>
    private static async Task<IResult?> GuardTopologyWriteAsync(Guid warehouseId, ICurrentUser current, WarehouseDbContext db, CancellationToken ct)
    {
        if (current.OrganizationId is null)
        {
            return CatalogHelpers.NoOrg();
        }

        if (!current.CanAccessWarehouse(warehouseId))
        {
            return Results.Forbid();
        }

        return await db.Warehouses.AnyAsync(w => w.Id == warehouseId, ct) ? null : Results.NotFound();
    }
}

internal sealed record CreateWarehouseRequest(string Code, string Name);
internal sealed record WarehouseResponse(Guid Id, string Code, string Name, bool IsActive);
internal sealed record CreateZoneRequest(string Code, string Name);
internal sealed record ZoneResponse(Guid Id, string Code, string Name);
internal sealed record CreateLocationRequest(string Code, LocationType Type, Guid? ZoneId, string? Aisle, string? Rack, string? Level, string? Bin, decimal? MaxWeight, decimal? MaxVolume);
internal sealed record LocationResponse(Guid Id, string Code, string Type, Guid? ZoneId, bool IsPickable, bool IsReceivable, bool IsActive);
internal sealed record CreateDockRequest(string Code, string Name, DockDirection Direction);
internal sealed record DockResponse(Guid Id, string Code, string Name, string Direction);
