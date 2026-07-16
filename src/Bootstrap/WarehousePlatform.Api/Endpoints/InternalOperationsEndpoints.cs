using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.InternalOperations.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.InternalOperations;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.Api.Endpoints;

internal static class InternalOperationsEndpoints
{
    public static void MapInternalOperationsEndpoints(this IEndpointRouteBuilder app)
    {
        MapRelocations(app);
        MapTransfers(app);
        MapReservations(app);
        MapStockStatus(app);
        MapScrap(app);
        MapAdjustments(app);
        MapCounts(app);
        MapReplenishment(app);
        MapPolicies(app);
    }

    private static void MapRelocations(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/internal/relocations");

        group.MapPost("/", async (RelocateRequest request, [FromHeader(Name = "Idempotency-Key")] string? key,
            ICurrentUser current, InternalOperationsService svc, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var result = await svc.RelocateAsync(request.WarehouseId, request.ItemId, request.Quantity,
                request.LotNumber, request.SerialNumber, request.FromLocationId, request.ToLocationId, key, ct);
            return result.IsSuccess
                ? Results.Created($"/api/v1/internal/relocations/{result.Value.Id}", new { result.Value.Id })
                : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalRelocate);

        group.MapGet("/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var task = await db.RelocationTasks.Where(t => t.Id == id)
                .Select(t => new RelocationResponse(t.Id, t.WarehouseId, t.ItemId, t.Quantity, t.FromLocationId, t.ToLocationId, t.Status.ToString()))
                .FirstOrDefaultAsync(ct);
            return task is null ? Results.NotFound() : Results.Ok(task);
        }).RequirePermission(Permissions.InternalRead);

        group.MapPost("/{id:guid}/reverse", async (Guid id, ReasonRequest? request, InternalOperationsService svc, CancellationToken ct) =>
        {
            var result = await svc.ReverseRelocationAsync(id, request?.ReasonCodeId, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalRelocate);
    }

    private static void MapTransfers(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/internal/transfers");

        group.MapPost("/", async (CreateTransferRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            if (!current.CanAccessWarehouse(request.SourceWarehouseId) || !current.CanAccessWarehouse(request.DestinationWarehouseId))
            {
                return Results.Forbid();
            }

            var transfer = WarehouseTransfer.Create(org, request.SourceWarehouseId, request.SourceLocationId,
                request.DestinationWarehouseId, request.DestinationLocationId, current.Subject ?? "system");
            foreach (var line in request.Lines)
            {
                transfer.AddLine(line.ItemId, line.Quantity, line.LotNumber, line.SerialNumber);
            }

            db.WarehouseTransfers.Add(transfer);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/internal/transfers/{transfer.Id}", new { transfer.Id });
        }).RequirePermission(Permissions.InternalTransferRequest);

        group.MapGet("/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var transfer = await db.WarehouseTransfers.Where(t => t.Id == id)
                .Select(t => new TransferResponse(t.Id, t.SourceWarehouseId, t.DestinationWarehouseId, t.Status.ToString(),
                    t.Lines.Select(l => new TransferLineResponse(l.Id, l.ItemId, l.Quantity, l.ShippedQty, l.ReceivedQty)).ToArray()))
                .FirstOrDefaultAsync(ct);
            return transfer is null ? Results.NotFound() : Results.Ok(transfer);
        }).RequirePermission(Permissions.InternalRead);

        group.MapPost("/{id:guid}/approve", async (Guid id, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            var transfer = await db.WarehouseTransfers.FirstOrDefaultAsync(t => t.Id == id, ct);
            if (transfer is null)
            {
                return Results.NotFound();
            }

            var approve = transfer.Approve(current.Subject ?? "system");
            if (approve.IsFailure)
            {
                return InventoryProblem.From(approve.Error);
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.InternalTransferApprove);

        group.MapPost("/{id:guid}/post", async (Guid id, InternalOperationsService svc, CancellationToken ct) =>
        {
            var result = await svc.PostTransferAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalTransferPost);

        group.MapPost("/{id:guid}/receive", async (Guid id, ReceiveTransferRequest request, InternalOperationsService svc, CancellationToken ct) =>
        {
            var receipts = request.Lines.ToDictionary(l => l.LineId, l => l.Quantity);
            var result = await svc.ReceiveTransferAsync(id, receipts, request.Close, request.TransitLossReasonCodeId, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalTransferReceive);

        group.MapPost("/{id:guid}/cancel", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var transfer = await db.WarehouseTransfers.FirstOrDefaultAsync(t => t.Id == id, ct);
            if (transfer is null)
            {
                return Results.NotFound();
            }

            var cancel = transfer.Cancel();
            if (cancel.IsFailure)
            {
                return InventoryProblem.From(cancel.Error);
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.InternalTransferRequest);
    }

    private static void MapReservations(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/internal/reservations");

        // Reservation = allocation of Available stock at a specific StockKey (location + optional lot). See ADR-0010.
        group.MapPost("/", async (ReserveRequest request, [FromHeader(Name = "Idempotency-Key")] string? key,
            ICurrentUser current, MovementEngine engine, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var command = new ReserveCommand(request.WarehouseId, request.ItemId, request.LocationId,
                request.LotNumber, request.SerialNumber, request.Quantity, request.DocumentRef, key);
            var result = await engine.ReserveAsync(command, ct);
            return result.IsSuccess
                ? Results.Created($"/api/v1/internal/reservations/{result.Value.ReservationId}", result.Value)
                : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalReservationManage);

        group.MapDelete("/{id:guid}", async (Guid id, MovementEngine engine, CancellationToken ct) =>
        {
            var result = await engine.ReleaseReservationAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalReservationManage);
    }

    private static void MapStockStatus(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/internal/stock");

        group.MapPost("/block", async (StatusRequest request, [FromHeader(Name = "Idempotency-Key")] string? key,
            ICurrentUser current, InternalOperationsService svc, CancellationToken ct) =>
            await StatusChange(request, StockStatus.Available, StockStatus.Blocked, key, current, svc, ct))
            .RequirePermission(Permissions.InternalStockBlock);

        group.MapPost("/unblock", async (StatusRequest request, [FromHeader(Name = "Idempotency-Key")] string? key,
            ICurrentUser current, InternalOperationsService svc, CancellationToken ct) =>
            await StatusChange(request, StockStatus.Blocked, StockStatus.Available, key, current, svc, ct))
            .RequirePermission(Permissions.InternalStockUnblock);

        group.MapPost("/status-change", async (StatusChangeRequest request, [FromHeader(Name = "Idempotency-Key")] string? key,
            ICurrentUser current, InternalOperationsService svc, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var result = await svc.ChangeStatusAsync(request.WarehouseId, request.ItemId, request.LocationId,
                request.LotNumber, request.SerialNumber, request.FromStatus, request.ToStatus, request.Quantity, key, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalStatusChange);
    }

    private static async Task<IResult> StatusChange(StatusRequest request, StockStatus from, StockStatus to,
        string? key, ICurrentUser current, InternalOperationsService svc, CancellationToken ct)
    {
        if (!current.CanAccessWarehouse(request.WarehouseId))
        {
            return Results.Forbid();
        }

        var result = await svc.ChangeStatusAsync(request.WarehouseId, request.ItemId, request.LocationId,
            request.LotNumber, request.SerialNumber, from, to, request.Quantity, key, ct);
        return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
    }

    private static void MapScrap(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/internal/scrap");

        group.MapPost("/", async (CreateScrapRequest request, ICurrentUser current, WarehouseDbContext db,
            InternalOperationsService svc, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var scrap = ScrapOrder.Create(org, request.WarehouseId, request.ItemId, request.LocationId, request.Quantity,
                request.LotNumber, request.SerialNumber, request.ReasonCodeId, current.Subject ?? "system");
            db.ScrapOrders.Add(scrap);
            await db.SaveChangesAsync(ct);

            var threshold = await db.Warehouses.Where(w => w.Id == request.WarehouseId).Select(w => w.ApprovalThresholdQty).FirstOrDefaultAsync(ct);
            if (request.Quantity > threshold)
            {
                return Results.Created($"/api/v1/internal/scrap/{scrap.Id}", new { scrap.Id, status = "PendingApproval" });
            }

            var post = await svc.PostScrapAsync(scrap.Id, ct);
            return post.IsSuccess
                ? Results.Created($"/api/v1/internal/scrap/{scrap.Id}", new { scrap.Id, status = "Posted" })
                : InventoryProblem.From(post.Error);
        }).RequirePermission(Permissions.InternalScrapCreate);

        group.MapPost("/{id:guid}/approve", async (Guid id, ICurrentUser current, WarehouseDbContext db,
            InternalOperationsService svc, CancellationToken ct) =>
        {
            var scrap = await db.ScrapOrders.FirstOrDefaultAsync(s => s.Id == id, ct);
            if (scrap is null)
            {
                return Results.NotFound();
            }

            var approve = scrap.Approve(current.Subject ?? "system");
            if (approve.IsFailure)
            {
                return InventoryProblem.From(approve.Error);
            }

            await db.SaveChangesAsync(ct);
            var post = await svc.PostScrapAsync(id, ct);
            return post.IsSuccess ? Results.NoContent() : InventoryProblem.From(post.Error);
        }).RequirePermission(Permissions.InternalScrapApprove);

        group.MapPost("/{id:guid}/reverse", async (Guid id, ReasonRequest? request, InternalOperationsService svc, CancellationToken ct) =>
        {
            var result = await svc.ReverseScrapAsync(id, request?.ReasonCodeId, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalScrapApprove);
    }

    private static void MapAdjustments(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/internal/adjustments");

        group.MapPost("/", async (CreateAdjustmentRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var adjustment = StockAdjustment.Create(org, request.WarehouseId, request.ReasonCodeId, current.Subject ?? "system");
            foreach (var line in request.Lines)
            {
                adjustment.AddLine(line.ItemId, line.LocationId, line.LotNumber, line.SerialNumber, line.Delta);
            }

            db.StockAdjustments.Add(adjustment);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/internal/adjustments/{adjustment.Id}", new { adjustment.Id });
        }).RequirePermission(Permissions.InternalAdjustmentCreate);

        group.MapPost("/{id:guid}/approve", async (Guid id, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            var adjustment = await db.StockAdjustments.FirstOrDefaultAsync(a => a.Id == id, ct);
            if (adjustment is null)
            {
                return Results.NotFound();
            }

            var approve = adjustment.Approve(current.Subject ?? "system");
            if (approve.IsFailure)
            {
                return InventoryProblem.From(approve.Error);
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.InternalAdjustmentApprove);

        group.MapPost("/{id:guid}/post", async (Guid id, InternalOperationsService svc, CancellationToken ct) =>
        {
            var result = await svc.PostAdjustmentAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalAdjustmentPost);

        group.MapPost("/{id:guid}/reverse", async (Guid id, ReasonRequest? request, InternalOperationsService svc, CancellationToken ct) =>
        {
            var result = await svc.ReverseAdjustmentAsync(id, request?.ReasonCodeId, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalAdjustmentPost);
    }

    private static void MapCounts(IEndpointRouteBuilder app)
    {
        // Cycle counts and physical inventories share one aggregate (StockCount) with a Kind discriminator.
        var cycle = app.MapGroup("/api/v1/internal/cycle-counts");
        cycle.MapPost("/", async (CreateCountRequest request, ICurrentUser current, InternalOperationsService svc, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var count = await svc.CreateCountAsync(request.WarehouseId, CountKind.Cycle, request.Blind, request.LocationId, ct);
            return Results.Created($"/api/v1/internal/cycle-counts/{count.Id}", new { count.Id });
        }).RequirePermission(Permissions.InternalCountExecute);
        cycle.MapPost("/{id:guid}/count", RecordCount).RequirePermission(Permissions.InternalCountExecute);
        cycle.MapPost("/{id:guid}/post", PostCount).RequirePermission(Permissions.InternalCountPost);
        cycle.MapGet("/{id:guid}", GetCount).RequirePermission(Permissions.InternalRead);

        var physical = app.MapGroup("/api/v1/internal/physical-inventories");
        physical.MapPost("/", async (CreateCountRequest request, ICurrentUser current, InternalOperationsService svc, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var count = await svc.CreateCountAsync(request.WarehouseId, CountKind.Physical, request.Blind, request.LocationId, ct);
            return Results.Created($"/api/v1/internal/physical-inventories/{count.Id}", new { count.Id });
        }).RequirePermission(Permissions.InternalCountExecute);
        physical.MapPost("/{id:guid}/freeze", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var count = await db.StockCounts.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (count is null)
            {
                return Results.NotFound();
            }

            var freeze = count.Freeze();
            if (freeze.IsFailure)
            {
                return InventoryProblem.From(freeze.Error);
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.InternalCountExecute);
        physical.MapPost("/{id:guid}/count", RecordCount).RequirePermission(Permissions.InternalCountExecute);
        physical.MapPost("/{id:guid}/post", PostCount).RequirePermission(Permissions.InternalCountPost);
        physical.MapGet("/{id:guid}", GetCount).RequirePermission(Permissions.InternalRead);
    }

    private static async Task<IResult> RecordCount(Guid id, RecordCountRequest request, WarehouseDbContext db, CancellationToken ct)
    {
        var count = await db.StockCounts.Include(c => c.Lines).FirstOrDefaultAsync(c => c.Id == id, ct);
        if (count is null)
        {
            return Results.NotFound();
        }

        var record = count.RecordCount(request.LineId, request.CountedQty);
        if (record.IsFailure)
        {
            return InventoryProblem.From(record.Error);
        }

        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> PostCount(Guid id, InternalOperationsService svc, CancellationToken ct)
    {
        var result = await svc.PostCountAsync(id, ct);
        return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
    }

    private static async Task<IResult> GetCount(Guid id, WarehouseDbContext db, CancellationToken ct)
    {
        var count = await db.StockCounts.Where(c => c.Id == id)
            .Select(c => new CountResponse(c.Id, c.WarehouseId, c.Kind.ToString(), c.Blind, c.Status.ToString(),
                c.Lines.Select(l => new CountLineResponse(l.Id, l.ItemId, l.LocationId, c.Blind ? null : l.SystemQty, l.CountedQty)).ToArray()))
            .FirstOrDefaultAsync(ct);
        return count is null ? Results.NotFound() : Results.Ok(count);
    }

    private static void MapReplenishment(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/internal/replenishment-tasks");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.ReplenishmentTasks.Where(t => t.Status == ReplenishmentStatus.Pending).OrderBy(t => t.Id)
                .Select(t => new ReplenishmentResponse(t.Id, t.WarehouseId, t.ItemId, t.Quantity, t.FromLocationId, t.ToLocationId, t.Status.ToString()))
                .ToListAsync(ct))
            .RequirePermission(Permissions.InternalRead);

        group.MapPost("/generate", async (GenerateReplenishmentRequest request, ICurrentUser current, InternalOperationsService svc, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var tasks = await svc.GenerateReplenishmentAsync(request.WarehouseId, request.MinQty, ct);
            return Results.Ok(new { count = tasks.Count, ids = tasks.Select(t => t.Id).ToArray() });
        }).RequirePermission(Permissions.InternalReplenishmentManage);

        group.MapPost("/{id:guid}/complete", async (Guid id, InternalOperationsService svc, CancellationToken ct) =>
        {
            var result = await svc.CompleteReplenishmentAsync(id, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.InternalReplenishmentManage);
    }

    private static void MapPolicies(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/internal/warehouses/{id:guid}/policies", async (Guid id, WarehousePolicyRequest request,
            ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(id))
            {
                return Results.Forbid();
            }

            var warehouse = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == id, ct);
            if (warehouse is null)
            {
                return Results.NotFound();
            }

            warehouse.SetNegativeStockPolicy(request.AllowNegativeStock);
            warehouse.SetApprovalThreshold(request.ApprovalThresholdQty);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.InternalNegativeStockManage);
    }
}

internal sealed record RelocateRequest(Guid WarehouseId, Guid ItemId, decimal Quantity, string? LotNumber, string? SerialNumber, Guid FromLocationId, Guid ToLocationId);
internal sealed record RelocationResponse(Guid Id, Guid WarehouseId, Guid ItemId, decimal Quantity, Guid FromLocationId, Guid ToLocationId, string Status);
internal sealed record ReasonRequest(Guid? ReasonCodeId);
internal sealed record CreateTransferRequest(Guid SourceWarehouseId, Guid SourceLocationId, Guid DestinationWarehouseId, Guid DestinationLocationId, IReadOnlyList<CreateTransferLine> Lines);
internal sealed record CreateTransferLine(Guid ItemId, decimal Quantity, string? LotNumber, string? SerialNumber);
internal sealed record TransferResponse(Guid Id, Guid SourceWarehouseId, Guid DestinationWarehouseId, string Status, TransferLineResponse[] Lines);
internal sealed record TransferLineResponse(Guid Id, Guid ItemId, decimal Quantity, decimal ShippedQty, decimal ReceivedQty);
internal sealed record ReceiveTransferRequest(IReadOnlyList<ReceiveTransferLine> Lines, bool Close, Guid? TransitLossReasonCodeId);
internal sealed record ReceiveTransferLine(Guid LineId, decimal Quantity);
internal sealed record ReserveRequest(Guid WarehouseId, Guid ItemId, Guid LocationId, string? LotNumber, string? SerialNumber, decimal Quantity, string? DocumentRef);
internal sealed record StatusRequest(Guid WarehouseId, Guid ItemId, Guid LocationId, string? LotNumber, string? SerialNumber, decimal Quantity);
internal sealed record StatusChangeRequest(Guid WarehouseId, Guid ItemId, Guid LocationId, string? LotNumber, string? SerialNumber, decimal Quantity, StockStatus FromStatus, StockStatus ToStatus);
internal sealed record CreateScrapRequest(Guid WarehouseId, Guid ItemId, Guid LocationId, decimal Quantity, string? LotNumber, string? SerialNumber, Guid ReasonCodeId);
internal sealed record CreateAdjustmentRequest(Guid WarehouseId, Guid? ReasonCodeId, IReadOnlyList<CreateAdjustmentLine> Lines);
internal sealed record CreateAdjustmentLine(Guid ItemId, Guid LocationId, string? LotNumber, string? SerialNumber, decimal Delta);
internal sealed record CreateCountRequest(Guid WarehouseId, bool Blind, Guid? LocationId);
internal sealed record RecordCountRequest(Guid LineId, decimal CountedQty);
internal sealed record CountResponse(Guid Id, Guid WarehouseId, string Kind, bool Blind, string Status, CountLineResponse[] Lines);
internal sealed record CountLineResponse(Guid Id, Guid ItemId, Guid LocationId, decimal? SystemQty, decimal? CountedQty);
internal sealed record GenerateReplenishmentRequest(Guid WarehouseId, decimal MinQty);
internal sealed record ReplenishmentResponse(Guid Id, Guid WarehouseId, Guid ItemId, decimal Quantity, Guid FromLocationId, Guid ToLocationId, string Status);
internal sealed record WarehousePolicyRequest(bool AllowNegativeStock, decimal ApprovalThresholdQty);
