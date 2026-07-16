using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.Quality.Domain;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.Quality;

namespace WarehousePlatform.Api.Endpoints;

internal static class QualityEndpoints
{
    public static void MapQualityEndpoints(this IEndpointRouteBuilder app)
    {
        MapOrders(app);
        MapSamplingPlans(app);
        MapQuarantineAndRework(app);
        MapTraceability(app);
    }

    private static void MapOrders(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/quality/orders");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.QualityOrders.OrderByDescending(o => o.Id)
                .Select(o => new QualityOrderResponse(o.Id, o.WarehouseId, o.ItemId, o.LocationId, o.LotNumber, o.Quantity,
                    o.SampleSize, o.AcceptanceNumber, o.DefectsFound, o.Status.ToString()))
                .ToListAsync(ct))
            .RequirePermission(Permissions.QualityOrderManage);

        group.MapPost("/", async (CreateQualityOrderRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var order = QualityOrder.Create(org, request.WarehouseId, request.ItemId, request.LocationId, request.LotNumber, request.Quantity);
            db.QualityOrders.Add(order);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/quality/orders/{order.Id}", new { order.Id });
        }).RequirePermission(Permissions.QualityOrderManage);

        group.MapPost("/{id:guid}/sample", async (Guid id, SampleRequest request, QualityService svc, CancellationToken ct) =>
        {
            var result = await svc.SampleAsync(id, request.SamplingPlanId, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.QualityOrderManage);

        group.MapPost("/{id:guid}/inspect", async (Guid id, InspectRequest request, QualityService svc, CancellationToken ct) =>
        {
            var result = await svc.InspectAsync(id, request.DefectsFound, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.QualityInspect);

        group.MapPost("/{id:guid}/accept", async (Guid id, QualityService svc, CancellationToken ct) =>
        {
            var result = await svc.AcceptAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.QualityDisposition);

        group.MapPost("/{id:guid}/reject", async (Guid id, QualityService svc, CancellationToken ct) =>
        {
            var result = await svc.RejectAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.QualityDisposition);
    }

    private static void MapSamplingPlans(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/quality/sampling-plans");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.SamplingPlans.OrderBy(p => p.Code)
                .Select(p => new SamplingPlanResponse(p.Id, p.Code, p.Name, p.SampleSize, p.AcceptanceNumber))
                .ToListAsync(ct))
            .RequirePermission(Permissions.QualityOrderManage);

        group.MapPost("/", async (CreateSamplingPlanRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            var plan = SamplingPlan.Create(org, request.Code, request.Name, request.SampleSize, request.AcceptanceNumber);
            db.SamplingPlans.Add(plan);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/quality/sampling-plans/{plan.Id}", new { plan.Id });
        }).RequirePermission(Permissions.QualityOrderManage);
    }

    private static void MapQuarantineAndRework(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/quality/quarantine/release", async (ReleaseQuarantineRequest request, [Microsoft.AspNetCore.Mvc.FromHeader(Name = "Idempotency-Key")] string? key,
            ICurrentUser current, QualityService svc, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var result = await svc.ReleaseQuarantineAsync(request.WarehouseId, request.ItemId, request.LocationId, request.LotNumber, request.Quantity, key, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.QualityRelease);

        app.MapPost("/api/v1/quality/rework", async (CreateReworkRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var rework = ReworkOrder.Create(org, request.WarehouseId, request.ItemId, request.LocationId, request.LotNumber, request.Quantity);
            db.ReworkOrders.Add(rework);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/quality/rework/{rework.Id}", new { rework.Id });
        }).RequirePermission(Permissions.QualityDisposition);

        app.MapPost("/api/v1/quality/rework/{id:guid}/complete", async (Guid id, QualityService svc, CancellationToken ct) =>
        {
            var result = await svc.CompleteReworkAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.QualityDisposition);
    }

    private static void MapTraceability(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/quality/trace/backward", async (string? lot, string? serial, QualityService svc, CancellationToken ct) =>
            Results.Ok(await svc.BackwardTraceAsync(lot, serial, ct)))
            .RequirePermission(Permissions.QualityTraceRead);

        app.MapGet("/api/v1/quality/trace/forward", async (string? lot, string? serial, QualityService svc, CancellationToken ct) =>
            Results.Ok(await svc.ForwardTraceAsync(lot, serial, ct)))
            .RequirePermission(Permissions.QualityTraceRead);

        app.MapPost("/api/v1/quality/recall-simulations", async (RecallRequest request, QualityService svc, CancellationToken ct) =>
            Results.Ok(await svc.SimulateRecallAsync(request.Lot, request.Serial, ct)))
            .RequirePermission(Permissions.QualityRecallSimulate);

        app.MapGet("/api/v1/quality/expiry", async (int? window, QualityService svc, CancellationToken ct) =>
            Results.Ok(await svc.ExpiryAsync(window ?? 30, ct)))
            .RequirePermission(Permissions.QualityTraceRead);
    }
}

internal sealed record CreateQualityOrderRequest(Guid WarehouseId, Guid ItemId, Guid LocationId, string? LotNumber, decimal Quantity);
internal sealed record QualityOrderResponse(Guid Id, Guid WarehouseId, Guid ItemId, Guid LocationId, string? LotNumber, decimal Quantity, int SampleSize, int AcceptanceNumber, int? DefectsFound, string Status);
internal sealed record SampleRequest(Guid SamplingPlanId);
internal sealed record InspectRequest(int DefectsFound);
internal sealed record CreateSamplingPlanRequest(string Code, string Name, int SampleSize, int AcceptanceNumber);
internal sealed record SamplingPlanResponse(Guid Id, string Code, string Name, int SampleSize, int AcceptanceNumber);
internal sealed record ReleaseQuarantineRequest(Guid WarehouseId, Guid ItemId, Guid LocationId, string? LotNumber, decimal Quantity);
internal sealed record CreateReworkRequest(Guid WarehouseId, Guid ItemId, Guid LocationId, string? LotNumber, decimal Quantity);
internal sealed record RecallRequest(string? Lot, string? Serial);
