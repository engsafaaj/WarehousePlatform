using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.Replenishment;
using WarehousePlatform.Persistence.Reporting;

namespace WarehousePlatform.Api.Endpoints;

internal static class ReplenishmentReportingEndpoints
{
    public static void MapReplenishmentReportingEndpoints(this IEndpointRouteBuilder app)
    {
        MapReplenishment(app);
        MapReports(app);
        MapExports(app);
    }

    private static void MapReplenishment(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/replenishment");

        group.MapGet("/rules", (WarehouseDbContext db, CancellationToken ct) =>
            db.ReorderRules.OrderBy(r => r.ItemId)
                .Select(r => new ReorderRuleResponse(r.Id, r.WarehouseId, r.ItemId, r.MinQty, r.MaxQty, r.SafetyStock, r.ReorderPoint, r.ReorderQty, r.LeadTimeDays))
                .ToListAsync(ct))
            .RequirePermission(Permissions.ReplenishmentSuggestionsRead);

        group.MapPut("/rules", async (UpsertReorderRuleRequest request, ICurrentUser current, ReplenishmentService svc, CancellationToken ct) =>
        {
            if (!current.CanAccessWarehouse(request.WarehouseId))
            {
                return Results.Forbid();
            }

            var result = await svc.UpsertRuleAsync(request.WarehouseId, request.ItemId, request.MinQty, request.MaxQty,
                request.SafetyStock, request.ReorderPoint, request.ReorderQty, request.LeadTimeDays, ct);
            return result.IsSuccess ? Results.NoContent() : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.ReplenishmentRulesWrite);

        group.MapGet("/suggestions", async (string? type, ReplenishmentService svc, CancellationToken ct) =>
            string.Equals(type, "transfer", StringComparison.OrdinalIgnoreCase)
                ? Results.Ok(await svc.TransferSuggestionsAsync(ct))
                : Results.Ok(await svc.ReplenishmentSuggestionsAsync(ct)))
            .RequirePermission(Permissions.ReplenishmentSuggestionsRead);
    }

    private static void MapReports(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/reports");

        group.MapGet("/stock-card", async (Guid item, ReportingService svc, CancellationToken ct) =>
            Results.Ok(await svc.StockCardAsync(item, ct))).RequirePermission(Permissions.ReportingRead);

        group.MapGet("/movements", async (Guid? item, DateTimeOffset? from, DateTimeOffset? to, ReportingService svc, CancellationToken ct) =>
            Results.Ok(await svc.MovementsAsync(item, from, to, ct))).RequirePermission(Permissions.ReportingRead);

        group.MapGet("/receipts", async (ReportingService svc, CancellationToken ct) =>
            Results.Ok(await svc.ByMovementTypeAsync(MovementType.Receipt, ct))).RequirePermission(Permissions.ReportingRead);

        group.MapGet("/issues", async (ReportingService svc, CancellationToken ct) =>
            Results.Ok(await svc.ByMovementTypeAsync(MovementType.Issue, ct))).RequirePermission(Permissions.ReportingRead);

        group.MapGet("/below-min", async (ReportingService svc, CancellationToken ct) =>
            Results.Ok(await svc.BelowMinAsync(ct))).RequirePermission(Permissions.ReportingRead);

        app.MapGet("/api/v1/dashboard/summary", async (ReportingService svc, CancellationToken ct) =>
            Results.Ok(await svc.DashboardSummaryAsync(ct))).RequirePermission(Permissions.ReportingRead);
    }

    private static void MapExports(IEndpointRouteBuilder app)
    {
        // Synchronous, permissioned, org-scoped, CSV-injection-safe export (background job runner is runtime-gated).
        app.MapPost("/api/v1/exports", async (ExportRequest request, ReportingService svc, CancellationToken ct) =>
        {
            if (string.Equals(request.Report, "below-min", StringComparison.OrdinalIgnoreCase))
            {
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var rows = await svc.BelowMinAsync(ct);
                var csv = Csv.Write(
                    ["warehouseId", "itemId", "available", "minQty"],
                    rows.Select(r => new string?[] { r.WarehouseId.ToString(), r.ItemId.ToString(), r.Available.ToString(ci), r.MinQty.ToString(ci) }));
                return Results.Text(csv, "text/csv");
            }

            return CatalogHelpers.BadRequest("reporting.unknown_report", "Unknown or unsupported report for export.");
        }).RequirePermission(Permissions.ReportingExport);
    }
}

internal sealed record UpsertReorderRuleRequest(Guid WarehouseId, Guid ItemId, decimal MinQty, decimal MaxQty, decimal SafetyStock, decimal ReorderPoint, decimal ReorderQty, int LeadTimeDays);
internal sealed record ReorderRuleResponse(Guid Id, Guid WarehouseId, Guid ItemId, decimal MinQty, decimal MaxQty, decimal SafetyStock, decimal ReorderPoint, decimal ReorderQty, int LeadTimeDays);
internal sealed record ExportRequest(string Report, string? Format);
