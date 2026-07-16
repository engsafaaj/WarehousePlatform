using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.Inbound.Domain;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.Inbound;

namespace WarehousePlatform.Api.Endpoints;

internal static class InboundEndpoints
{
    public static void MapInboundEndpoints(this IEndpointRouteBuilder app)
    {
        MapExpectedReceipts(app);
        MapReceipts(app);
        MapPutaway(app);
    }

    private static void MapExpectedReceipts(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/inbound/expected-receipts");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.ExpectedReceipts.OrderByDescending(r => r.Id)
                .Select(r => new ExpectedReceiptResponse(r.Id, r.WarehouseId, r.SupplierRef, r.Status.ToString(),
                    r.Lines.Select(l => new ExpectedLineResponse(l.Id, l.ItemId, l.ExpectedQty, l.ReceivedQty, l.IsClosed)).ToArray()))
                .ToListAsync(ct))
            .RequirePermission(Permissions.InboundRead);

        group.MapPost("/", async (CreateExpectedReceiptRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            var receipt = ExpectedReceipt.Create(org, request.WarehouseId, request.SupplierRef);
            foreach (var line in request.Lines)
            {
                receipt.AddLine(line.ItemId, line.ExpectedQty, line.UnderTolerance, line.OverTolerance);
            }

            db.ExpectedReceipts.Add(receipt);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/inbound/expected-receipts/{receipt.Id}", new { receipt.Id });
        }).RequirePermission(Permissions.InboundExpectedReceiptWrite);

        group.MapPost("/{id:guid}/close", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var receipt = await db.ExpectedReceipts.FirstOrDefaultAsync(r => r.Id == id, ct);
            if (receipt is null)
            {
                return Results.NotFound();
            }

            receipt.Close();
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.InboundExpectedReceiptWrite);
    }

    private static void MapReceipts(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/inbound/receipts");

        group.MapPost("/", async (CreateReceiptRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            // Tolerance check against expected lines, unless the caller may override.
            var canOverride = current.HasPermission(Permissions.InboundReceiveToleranceOverride);
            foreach (var line in request.Lines.Where(l => l.ExpectedReceiptLineId is not null))
            {
                var expectedLine = await db.Set<ExpectedReceiptLine>().FirstOrDefaultAsync(l => l.Id == line.ExpectedReceiptLineId, ct);
                if (expectedLine is not null && !canOverride && !expectedLine.IsWithinTolerance(expectedLine.ReceivedQty + line.Quantity))
                {
                    return CatalogHelpers.BadRequest("inbound.tolerance_exceeded",
                        "Received quantity is outside the allowed tolerance; an override permission is required.");
                }
            }

            var receipt = GoodsReceipt.Create(org, request.WarehouseId, request.ExpectedReceiptId, request.ReceivingLocationId);
            foreach (var line in request.Lines)
            {
                receipt.AddLine(line.ItemId, line.Quantity, line.LotNumber, line.LotExpiry, line.SerialNumber,
                    line.ToInspection, line.ExpectedReceiptLineId, line.ReasonCodeId);
            }

            db.GoodsReceipts.Add(receipt);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/inbound/receipts/{receipt.Id}", new { receipt.Id });
        }).RequirePermission(Permissions.InboundReceive);

        group.MapGet("/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var receipt = await db.GoodsReceipts.Where(r => r.Id == id)
                .Select(r => new ReceiptResponse(r.Id, r.WarehouseId, r.ExpectedReceiptId, r.ReceivingLocationId, r.Status.ToString(),
                    r.Lines.Select(l => new ReceiptLineResponse(l.Id, l.ItemId, l.Quantity, l.LotNumber, l.SerialNumber, l.ToInspection)).ToArray()))
                .FirstOrDefaultAsync(ct);
            return receipt is null ? Results.NotFound() : Results.Ok(receipt);
        }).RequirePermission(Permissions.InboundRead);

        group.MapPost("/{id:guid}/post", async (Guid id, ICurrentUser current, InboundService inbound, WarehouseDbContext db, CancellationToken ct) =>
        {
            var warehouseId = await db.GoodsReceipts.Where(r => r.Id == id).Select(r => (Guid?)r.WarehouseId).FirstOrDefaultAsync(ct);
            if (warehouseId is null)
            {
                return Results.NotFound();
            }

            if (!current.CanAccessWarehouse(warehouseId.Value))
            {
                return Results.Forbid();
            }

            var result = await inbound.PostReceiptAsync(id, ct);
            return result.IsSuccess ? Results.Ok(new { id, status = result.Value.Status.ToString() }) : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InboundPost);

        group.MapPost("/{id:guid}/reverse", async (Guid id, ReverseReceiptRequest? request, InboundService inbound, CancellationToken ct) =>
        {
            var result = await inbound.ReverseReceiptAsync(id, request?.ReasonCodeId, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InboundReverse);

        group.MapPost("/{id:guid}/labels", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var receipt = await db.GoodsReceipts.Include(r => r.Lines).FirstOrDefaultAsync(r => r.Id == id, ct);
            if (receipt is null)
            {
                return Results.NotFound();
            }

            // Label payloads only (hardware printing is out of scope). One label per line/unit.
            var labels = receipt.Lines.Select(l => new LabelPayload(l.ItemId, l.LotNumber, l.SerialNumber, l.Quantity)).ToArray();
            return Results.Ok(labels);
        }).RequirePermission(Permissions.InboundRead);
    }

    private static void MapPutaway(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/inbound/putaway-tasks");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.PutawayTasks.Where(t => t.Status == PutawayStatus.Pending).OrderBy(t => t.Id)
                .Select(t => new PutawayTaskResponse(t.Id, t.WarehouseId, t.ItemId, t.Quantity, t.FromLocationId, t.SuggestedLocationId, t.Status.ToString()))
                .ToListAsync(ct))
            .RequirePermission(Permissions.InboundRead);

        group.MapPost("/{id:guid}/suggest-location", async (Guid id, InboundService inbound, CancellationToken ct) =>
        {
            var suggestion = await inbound.SuggestPutawayLocationAsync(id, ct);
            return suggestion is null ? Results.NotFound() : Results.Ok(new { suggestedLocationId = suggestion });
        }).RequirePermission(Permissions.InboundPutawayExecute);

        group.MapPost("/{id:guid}/complete", async (Guid id, CompletePutawayRequest request, ICurrentUser current, InboundService inbound, WarehouseDbContext db, CancellationToken ct) =>
        {
            var warehouseId = await db.PutawayTasks.Where(t => t.Id == id).Select(t => (Guid?)t.WarehouseId).FirstOrDefaultAsync(ct);
            if (warehouseId is null)
            {
                return Results.NotFound();
            }

            if (!current.CanAccessWarehouse(warehouseId.Value))
            {
                return Results.Forbid();
            }

            var result = await inbound.CompletePutawayAsync(id, request.ToLocationId, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InboundPutawayExecute);
    }
}

internal sealed record CreateExpectedReceiptRequest(Guid WarehouseId, string? SupplierRef, IReadOnlyList<CreateExpectedLine> Lines);
internal sealed record CreateExpectedLine(Guid ItemId, decimal ExpectedQty, decimal UnderTolerance, decimal OverTolerance);
internal sealed record ExpectedReceiptResponse(Guid Id, Guid WarehouseId, string? SupplierRef, string Status, ExpectedLineResponse[] Lines);
internal sealed record ExpectedLineResponse(Guid Id, Guid ItemId, decimal ExpectedQty, decimal ReceivedQty, bool IsClosed);
internal sealed record CreateReceiptRequest(Guid WarehouseId, Guid? ExpectedReceiptId, Guid ReceivingLocationId, IReadOnlyList<CreateReceiptLine> Lines);
internal sealed record CreateReceiptLine(Guid ItemId, decimal Quantity, string? LotNumber, DateOnly? LotExpiry, string? SerialNumber, bool ToInspection, Guid? ExpectedReceiptLineId, Guid? ReasonCodeId);
internal sealed record ReceiptResponse(Guid Id, Guid WarehouseId, Guid? ExpectedReceiptId, Guid ReceivingLocationId, string Status, ReceiptLineResponse[] Lines);
internal sealed record ReceiptLineResponse(Guid Id, Guid ItemId, decimal Quantity, string? LotNumber, string? SerialNumber, bool ToInspection);
internal sealed record ReverseReceiptRequest(Guid? ReasonCodeId);
internal sealed record LabelPayload(Guid ItemId, string? LotNumber, string? SerialNumber, decimal Quantity);
internal sealed record PutawayTaskResponse(Guid Id, Guid WarehouseId, Guid ItemId, decimal Quantity, Guid FromLocationId, Guid? SuggestedLocationId, string Status);
internal sealed record CompletePutawayRequest(Guid ToLocationId);
