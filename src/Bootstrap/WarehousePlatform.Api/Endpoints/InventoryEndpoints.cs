using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.Api.Endpoints;

internal static class InventoryEndpoints
{
    public static void MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/inventory");

        group.MapPost("/movements", async (
            MovementRequest request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ICurrentUser current, MovementEngine engine, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var command = new PostMovementCommand(
                request.WarehouseId, request.ItemId, request.MovementType, request.FromLocationId, request.ToLocationId,
                request.LotNumber, request.LotExpiry, request.SerialNumber, request.Quantity, request.UnitCost,
                request.ReasonCodeId, request.DocumentType, request.DocumentId, idempotencyKey);

            var result = await engine.PostMovementAsync(command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InventoryMovementPost);

        group.MapPost("/reservations", async (
            ReservationRequest request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            ICurrentUser current, MovementEngine engine, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var command = new ReserveCommand(request.WarehouseId, request.ItemId, request.LocationId,
                request.LotNumber, request.SerialNumber, request.Quantity, request.DocumentRef, idempotencyKey);
            var result = await engine.ReserveAsync(command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InventoryReservationManage);

        group.MapPost("/reservations/{id:guid}/release", async (Guid id, MovementEngine engine, CancellationToken ct) =>
        {
            var result = await engine.ReleaseReservationAsync(id, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InventoryReservationManage);

        group.MapPost("/reservations/{id:guid}/confirm", async (Guid id, MovementEngine engine, CancellationToken ct) =>
        {
            var result = await engine.ConfirmReservationAsync(id, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InventoryReservationManage);

        group.MapPost("/movements/{id:guid}/reverse", async (
            Guid id, ReverseRequest? request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            MovementEngine engine, CancellationToken ct) =>
        {
            var result = await engine.ReverseAsync(id, request?.ReasonCodeId, idempotencyKey, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InventoryReversalPost);

        group.MapGet("/balances", (Guid? itemId, Guid? warehouseId, Guid? locationId, WarehouseDbContext db, CancellationToken ct) =>
        {
            var query = db.StockBalances.AsQueryable();
            if (itemId is { } i)
            {
                query = query.Where(b => b.ItemId == i);
            }

            if (warehouseId is { } w)
            {
                query = query.Where(b => b.WarehouseId == w);
            }

            if (locationId is { } l)
            {
                query = query.Where(b => b.LocationId == l);
            }

            return query.OrderBy(b => b.ItemId).Take(500)
                .Select(b => new BalanceSnapshot(b.Id, b.WarehouseId, b.ItemId, b.LocationId, b.LotId, b.SerialId,
                    b.OnHand, b.Available, b.Reserved, b.Blocked, b.Quarantined, b.Version)).ToListAsync(ct);
        }).RequirePermission(Permissions.InventoryBalanceRead);

        group.MapGet("/ledger", (Guid? itemId, Guid? documentId, WarehouseDbContext db, CancellationToken ct) =>
        {
            var query = db.InventoryTransactions.AsQueryable();
            if (itemId is { } i)
            {
                query = query.Where(t => t.ItemId == i);
            }

            if (documentId is { } d)
            {
                query = query.Where(t => t.DocumentId == d);
            }

            return query.OrderByDescending(t => t.PostedAtUtc).Take(500)
                .Select(t => new LedgerEntryResponse(t.Id, t.ItemId, t.MovementType.ToString(), t.FromLocationId, t.ToLocationId,
                    t.LotId, t.SerialId, t.Quantity, t.ReversesTransactionId, t.PostedAtUtc)).ToListAsync(ct);
        }).RequirePermission(Permissions.InventoryLedgerRead);

        group.MapGet("/lots", (Guid? itemId, WarehouseDbContext db, CancellationToken ct) =>
        {
            var query = db.Lots.AsQueryable();
            if (itemId is { } i)
            {
                query = query.Where(l => l.ItemId == i);
            }

            return query.OrderBy(l => l.ExpiryDate)
                .Select(l => new LotResponse(l.Id, l.ItemId, l.LotNumber, l.ExpiryDate)).ToListAsync(ct);
        }).RequirePermission(Permissions.InventoryBalanceRead);

        group.MapGet("/serials/{serialNumber}", async (string serialNumber, WarehouseDbContext db, CancellationToken ct) =>
        {
            var serial = await db.SerialUnits.Where(s => s.SerialNumber == serialNumber)
                .Select(s => new SerialResponse(s.Id, s.ItemId, s.SerialNumber, s.CurrentLocationId, s.Status.ToString())).FirstOrDefaultAsync(ct);
            return serial is null ? Results.NotFound() : Results.Ok(serial);
        }).RequirePermission(Permissions.InventoryBalanceRead);

        group.MapPost("/reconcile", async (ICurrentUser current, InventoryReconciliation reconciliation, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            var report = await reconciliation.ReconcileAsync(org, ct);
            return Results.Ok(new ReconcileResponse(report.KeysChecked, report.Drift.Count, report.IsClean));
        }).RequirePermission(Permissions.InventoryReconcile);

        group.MapPost("/rebuild", async (ICurrentUser current, InventoryReconciliation reconciliation, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            var report = await reconciliation.RebuildAsync(org, ct);
            return Results.Ok(new ReconcileResponse(report.KeysChecked, report.Drift.Count, report.IsClean));
        }).RequirePermission(Permissions.InventoryRebuild);
    }
}

internal static class InventoryProblem
{
    public static IResult From(Error error)
    {
        var status = error.Code switch
        {
            var c when c.EndsWith("not_found", StringComparison.Ordinal) => StatusCodes.Status404NotFound,
            "no_organization_context" => StatusCodes.Status400BadRequest,
            "internal.sod_violation" => StatusCodes.Status403Forbidden,
            "internal.approval_required" => StatusCodes.Status409Conflict,
            "inventory.concurrency_conflict" or "inventory.idempotency_conflict" or "inventory.already_reversed"
                or "inventory.serial_already_on_hand" or "inventory.serial_already_issued" => StatusCodes.Status409Conflict,
            "inventory.insufficient_stock" or "inventory.reserved_insufficient"
                or "inventory.blocked_insufficient" or "inventory.quarantined_insufficient"
                or "inventory.reversal_insufficient" or "inventory.negative_stock_forbidden" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        };

        return Results.Problem(statusCode: status, title: error.Message,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}

internal sealed record MovementRequest(
    Guid WarehouseId, Guid ItemId, MovementType MovementType, Guid? FromLocationId, Guid? ToLocationId,
    string? LotNumber, DateOnly? LotExpiry, string? SerialNumber, decimal Quantity, decimal? UnitCost,
    Guid? ReasonCodeId, string? DocumentType, Guid? DocumentId);
internal sealed record ReservationRequest(Guid WarehouseId, Guid ItemId, Guid LocationId, string? LotNumber, string? SerialNumber, decimal Quantity, string? DocumentRef);
internal sealed record ReverseRequest(Guid? ReasonCodeId);
internal sealed record LedgerEntryResponse(Guid Id, Guid ItemId, string MovementType, Guid? FromLocationId, Guid? ToLocationId, Guid? LotId, Guid? SerialId, decimal Quantity, Guid? ReversesTransactionId, DateTimeOffset PostedAtUtc);
internal sealed record LotResponse(Guid Id, Guid ItemId, string LotNumber, DateOnly? ExpiryDate);
internal sealed record SerialResponse(Guid Id, Guid ItemId, string SerialNumber, Guid? CurrentLocationId, string Status);
internal sealed record ReconcileResponse(int KeysChecked, int DriftCount, bool IsClean);
