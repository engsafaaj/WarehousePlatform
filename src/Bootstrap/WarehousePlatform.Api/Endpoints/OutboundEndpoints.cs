using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.Outbound.Domain;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.Outbound;

namespace WarehousePlatform.Api.Endpoints;

internal static class OutboundEndpoints
{
    public static void MapOutboundEndpoints(this IEndpointRouteBuilder app)
    {
        MapIssueOrders(app);
        MapPicking(app);
        MapBackorders(app);
        MapPackaging(app);
        MapShipping(app);
    }

    private static async Task<bool> CanAccessOrderWarehouse(Guid orderId, ICurrentUser current, WarehouseDbContext db, CancellationToken ct)
    {
        var warehouseId = await db.IssueOrders.Where(o => o.Id == orderId).Select(o => (Guid?)o.WarehouseId).FirstOrDefaultAsync(ct);
        return warehouseId is { } w && current.CanAccessWarehouse(w);
    }

    private static void MapIssueOrders(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/outbound/issue-orders");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.IssueOrders.OrderByDescending(o => o.Id)
                .Select(o => new IssueOrderResponse(o.Id, o.WarehouseId, o.Type.ToString(), o.Reference, o.Status.ToString(),
                    o.Lines.Select(l => new IssueOrderLineResponse(l.Id, l.ItemId, l.Quantity, l.RemovalStrategy.ToString(), l.AllocatedQty, l.PickedQty, l.ShippedQty)).ToArray()))
                .ToListAsync(ct))
            .RequirePermission(Permissions.OutboundRead);

        group.MapGet("/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var order = await db.IssueOrders.Where(o => o.Id == id)
                .Select(o => new IssueOrderResponse(o.Id, o.WarehouseId, o.Type.ToString(), o.Reference, o.Status.ToString(),
                    o.Lines.Select(l => new IssueOrderLineResponse(l.Id, l.ItemId, l.Quantity, l.RemovalStrategy.ToString(), l.AllocatedQty, l.PickedQty, l.ShippedQty)).ToArray()))
                .FirstOrDefaultAsync(ct);
            return order is null ? Results.NotFound() : Results.Ok(order);
        }).RequirePermission(Permissions.OutboundRead);

        group.MapPost("/", async (CreateIssueOrderRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var order = IssueOrder.Create(org, request.WarehouseId, request.Type, request.Reference, request.TransferId);
            foreach (var line in request.Lines)
            {
                order.AddLine(line.ItemId, line.Quantity, line.RemovalStrategy);
            }

            db.IssueOrders.Add(order);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/outbound/issue-orders/{order.Id}", new { order.Id });
        }).RequirePermission(Permissions.OutboundIssueOrderWrite);

        group.MapPost("/{id:guid}/allocate", async (Guid id, ICurrentUser current, OutboundService svc, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (!await CanAccessOrderWarehouse(id, current, db, ct))
            {
                return Results.Forbid();
            }

            var result = await svc.AllocateAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.OutboundAllocate);

        group.MapPost("/{id:guid}/cancel", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var order = await db.IssueOrders.FirstOrDefaultAsync(o => o.Id == id, ct);
            if (order is null)
            {
                return Results.NotFound();
            }

            var cancel = order.Cancel();
            if (cancel.IsFailure)
            {
                return InventoryProblem.From(cancel.Error);
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.OutboundIssueOrderWrite);

        // Substitution is pre-allocation and line-level (elevated permission + active-item policy). See ADR-0011.
        group.MapPost("/{id:guid}/lines/{lineId:guid}/substitute", async (Guid id, Guid lineId, SubstituteRequest request, OutboundService svc, CancellationToken ct) =>
        {
            var result = await svc.SubstituteAsync(lineId, request.SubstituteItemId, request.Reason, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.OutboundSubstitute);

        group.MapPost("/{id:guid}/stage", async (Guid id, OutboundService svc, CancellationToken ct) =>
        {
            var result = await svc.StageAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.OutboundPack);
    }

    private static void MapPicking(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/outbound/pick-tasks");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.Allocations.Where(a => a.Status == AllocationStatus.Allocated).OrderBy(a => a.Id)
                .Select(a => new PickTaskResponse(a.Id, a.IssueOrderId, a.ItemId, a.Quantity, a.LocationId, a.LotNumber, a.SerialTracked, a.Status.ToString()))
                .ToListAsync(ct))
            .RequirePermission(Permissions.OutboundRead);

        group.MapPost("/{id:guid}/pick", async (Guid id, PickRequest request, [FromHeader(Name = "Idempotency-Key")] string? key, OutboundService svc, CancellationToken ct) =>
        {
            var result = await svc.PickAsync(id, request.PickedQty, request.SerialNumber, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.OutboundPick);
    }

    private static void MapBackorders(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/outbound/backorders");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.Backorders.Where(b => b.Status == BackorderStatus.Open).OrderBy(b => b.Id)
                .Select(b => new BackorderResponse(b.Id, b.IssueOrderId, b.ItemId, b.Quantity, b.Status.ToString()))
                .ToListAsync(ct))
            .RequirePermission(Permissions.OutboundRead);

        group.MapPost("/{id:guid}/release", async (Guid id, OutboundService svc, CancellationToken ct) =>
        {
            var result = await svc.ReleaseBackorderAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.OutboundAllocate);
    }

    private static void MapPackaging(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/outbound/issue-orders/{id:guid}/packages", async (Guid id, CreatePackageRequest request, OutboundService svc, CancellationToken ct) =>
        {
            var contents = request.Contents.Select(c => (c.ItemId, c.Quantity, c.SerialNumber)).ToList();
            var result = await svc.PackAsync(id, request.Code, contents, ct);
            return result.IsSuccess
                ? Results.Created($"/api/v1/outbound/packages/{result.Value.Id}", new { result.Value.Id })
                : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.OutboundPack);

        app.MapGet("/api/v1/outbound/packages/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var package = await db.Packages.Where(p => p.Id == id)
                .Select(p => new PackageResponse(p.Id, p.IssueOrderId, p.Code, p.Status.ToString(),
                    p.Contents.Select(c => new PackageContentResponse(c.ItemId, c.Quantity, c.SerialNumber)).ToArray()))
                .FirstOrDefaultAsync(ct);
            return package is null ? Results.NotFound() : Results.Ok(package);
        }).RequirePermission(Permissions.OutboundRead);
    }

    private static void MapShipping(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/outbound/issue-orders/{id:guid}/dispatch", async (Guid id, DispatchRequest? request, [FromHeader(Name = "Idempotency-Key")] string? key,
            ICurrentUser current, OutboundService svc, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (!await CanAccessOrderWarehouse(id, current, db, ct))
            {
                return Results.Forbid();
            }

            var result = await svc.DispatchAsync(id, request?.Carrier, request?.TrackingReference, ct);
            return result.IsSuccess
                ? Results.Created($"/api/v1/outbound/dispatches/{result.Value.Id}", new { result.Value.Id, status = result.Value.Status.ToString() })
                : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.OutboundDispatch);

        app.MapGet("/api/v1/outbound/dispatches/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var dispatch = await db.Dispatches.Where(d => d.Id == id)
                .Select(d => new DispatchResponse(d.Id, d.IssueOrderId, d.WarehouseId, d.Carrier, d.TrackingReference, d.Status.ToString(),
                    d.PodReceivedBy, d.PodSignedAtUtc,
                    d.Lines.Select(l => new DispatchLineResponse(l.ItemId, l.Quantity, l.SerialNumber)).ToArray()))
                .FirstOrDefaultAsync(ct);
            return dispatch is null ? Results.NotFound() : Results.Ok(dispatch);
        }).RequirePermission(Permissions.OutboundRead);

        app.MapGet("/api/v1/outbound/dispatches/{id:guid}/document", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var dispatch = await db.Dispatches.Where(d => d.Id == id)
                .Select(d => new DispatchDocument(d.Id, d.IssueOrderId, d.Carrier, d.TrackingReference, d.Status.ToString(),
                    d.Lines.Select(l => new DispatchLineResponse(l.ItemId, l.Quantity, l.SerialNumber)).ToArray()))
                .FirstOrDefaultAsync(ct);
            return dispatch is null ? Results.NotFound() : Results.Ok(dispatch);
        }).RequirePermission(Permissions.OutboundRead);

        app.MapPost("/api/v1/outbound/dispatches/{id:guid}/reverse", async (Guid id, ReasonRequest? request, OutboundService svc, CancellationToken ct) =>
        {
            var result = await svc.ReverseDispatchAsync(id, request?.ReasonCodeId, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.OutboundDispatchReverse);

        app.MapPost("/api/v1/outbound/dispatches/{id:guid}/proof-of-delivery", async (Guid id, PodRequest request, OutboundService svc, CancellationToken ct) =>
        {
            var result = await svc.CaptureProofOfDeliveryAsync(id, request.ReceivedBy, request.SignedAtUtc, request.Notes, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.OutboundPodCapture);
    }
}

internal sealed record CreateIssueOrderRequest(Guid WarehouseId, IssueOrderType Type, string? Reference, Guid? TransferId, IReadOnlyList<CreateIssueOrderLine> Lines);
internal sealed record CreateIssueOrderLine(Guid ItemId, decimal Quantity, RemovalStrategy RemovalStrategy);
internal sealed record IssueOrderResponse(Guid Id, Guid WarehouseId, string Type, string? Reference, string Status, IssueOrderLineResponse[] Lines);
internal sealed record IssueOrderLineResponse(Guid Id, Guid ItemId, decimal Quantity, string RemovalStrategy, decimal AllocatedQty, decimal PickedQty, decimal ShippedQty);
internal sealed record SubstituteRequest(Guid SubstituteItemId, string Reason);
internal sealed record PickTaskResponse(Guid Id, Guid IssueOrderId, Guid ItemId, decimal Quantity, Guid? LocationId, string? LotNumber, bool SerialTracked, string Status);
internal sealed record PickRequest(decimal PickedQty, string? SerialNumber);
internal sealed record BackorderResponse(Guid Id, Guid IssueOrderId, Guid ItemId, decimal Quantity, string Status);
internal sealed record CreatePackageRequest(string Code, IReadOnlyList<CreatePackageContent> Contents);
internal sealed record CreatePackageContent(Guid ItemId, decimal Quantity, string? SerialNumber);
internal sealed record PackageResponse(Guid Id, Guid IssueOrderId, string Code, string Status, PackageContentResponse[] Contents);
internal sealed record PackageContentResponse(Guid ItemId, decimal Quantity, string? SerialNumber);
internal sealed record DispatchRequest(string? Carrier, string? TrackingReference);
internal sealed record DispatchResponse(Guid Id, Guid IssueOrderId, Guid WarehouseId, string? Carrier, string? TrackingReference, string Status, string? PodReceivedBy, DateTimeOffset? PodSignedAtUtc, DispatchLineResponse[] Lines);
internal sealed record DispatchLineResponse(Guid ItemId, decimal Quantity, string? SerialNumber);
internal sealed record DispatchDocument(Guid DispatchId, Guid IssueOrderId, string? Carrier, string? TrackingReference, string Status, DispatchLineResponse[] Lines);
internal sealed record PodRequest(string ReceivedBy, DateTimeOffset SignedAtUtc, string? Notes);
