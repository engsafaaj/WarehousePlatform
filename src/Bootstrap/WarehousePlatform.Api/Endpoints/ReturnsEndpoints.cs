using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.Returns.Domain;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.Returns;

namespace WarehousePlatform.Api.Endpoints;

internal static class ReturnsEndpoints
{
    public static void MapReturnsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/returns");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.ReturnOrders.OrderByDescending(r => r.Id)
                .Select(r => new ReturnResponse(r.Id, r.WarehouseId, r.Type.ToString(), r.DispatchId, r.Status.ToString(),
                    r.Lines.Select(l => new ReturnLineResponse(l.Id, l.ItemId, l.Quantity, l.LotNumber, l.SerialNumber, l.Disposition == null ? null : l.Disposition.ToString())).ToArray()))
                .ToListAsync(ct))
            .RequirePermission(Permissions.ReturnsCreate);

        group.MapGet("/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var order = await db.ReturnOrders.Where(r => r.Id == id)
                .Select(r => new ReturnResponse(r.Id, r.WarehouseId, r.Type.ToString(), r.DispatchId, r.Status.ToString(),
                    r.Lines.Select(l => new ReturnLineResponse(l.Id, l.ItemId, l.Quantity, l.LotNumber, l.SerialNumber, l.Disposition == null ? null : l.Disposition.ToString())).ToArray()))
                .FirstOrDefaultAsync(ct);
            return order is null ? Results.NotFound() : Results.Ok(order);
        }).RequirePermission(Permissions.ReturnsCreate);

        group.MapPost("/", async (CreateReturnRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var order = ReturnOrder.Create(org, request.WarehouseId, request.Type, request.ReturnLocationId, request.DispatchId, request.RmaId, request.Reason);
            foreach (var line in request.Lines)
            {
                order.AddLine(line.ItemId, line.Quantity, line.LotNumber, line.LotExpiry, line.SerialNumber);
            }

            db.ReturnOrders.Add(order);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/returns/{order.Id}", new { order.Id });
        }).RequirePermission(Permissions.ReturnsCreate);

        group.MapPost("/{id:guid}/receive", async (Guid id, ICurrentUser current, ReturnsService svc, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (!await CanAccess(id, current, db, ct))
            {
                return Results.Forbid();
            }

            var result = await svc.ReceiveAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.ReturnsReceive);

        group.MapPost("/{id:guid}/disposition", async (Guid id, DispositionRequest request, [FromHeader(Name = "Idempotency-Key")] string? key,
            ICurrentUser current, ReturnsService svc, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (!await CanAccess(id, current, db, ct))
            {
                return Results.Forbid();
            }

            var result = await svc.DispositionLineAsync(id, request.LineId, request.Disposition, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.ReturnsDisposition);

        group.MapPost("/{id:guid}/reverse", async (Guid id, ReasonRequest? request, ReturnsService svc, CancellationToken ct) =>
        {
            var result = await svc.ReverseAsync(id, request?.ReasonCodeId, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.ReturnsReverse);

        group.MapPost("/rmas", async (CreateRmaRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            var rma = Rma.Create(org, request.Code, request.CustomerReference);
            db.Rmas.Add(rma);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/returns/rmas/{rma.Id}", new { rma.Id });
        }).RequirePermission(Permissions.ReturnsCreate);

        group.MapGet("/rmas/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var rma = await db.Rmas.Where(r => r.Id == id)
                .Select(r => new RmaResponse(r.Id, r.Code, r.CustomerReference, r.Status.ToString())).FirstOrDefaultAsync(ct);
            return rma is null ? Results.NotFound() : Results.Ok(rma);
        }).RequirePermission(Permissions.ReturnsCreate);
    }

    private static async Task<bool> CanAccess(Guid returnId, ICurrentUser current, WarehouseDbContext db, CancellationToken ct)
    {
        var warehouseId = await db.ReturnOrders.Where(r => r.Id == returnId).Select(r => (Guid?)r.WarehouseId).FirstOrDefaultAsync(ct);
        return warehouseId is { } w && current.CanAccessWarehouse(w);
    }
}

internal sealed record CreateReturnRequest(Guid WarehouseId, ReturnType Type, Guid ReturnLocationId, Guid? DispatchId, Guid? RmaId, string? Reason, IReadOnlyList<CreateReturnLine> Lines);
internal sealed record CreateReturnLine(Guid ItemId, decimal Quantity, string? LotNumber, DateOnly? LotExpiry, string? SerialNumber);
internal sealed record ReturnResponse(Guid Id, Guid WarehouseId, string Type, Guid? DispatchId, string Status, ReturnLineResponse[] Lines);
internal sealed record ReturnLineResponse(Guid Id, Guid ItemId, decimal Quantity, string? LotNumber, string? SerialNumber, string? Disposition);
internal sealed record DispositionRequest(Guid LineId, DispositionType Disposition);
internal sealed record CreateRmaRequest(string Code, string? CustomerReference);
internal sealed record RmaResponse(Guid Id, string Code, string? CustomerReference, string Status);
