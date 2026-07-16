using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.Catalog.Domain;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.Api.Endpoints;

internal static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        MapUoms(app);
        MapCategories(app);
        MapItems(app);
        MapReasonCodes(app);
    }

    private static void MapUoms(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/uoms");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.UnitsOfMeasure.OrderBy(u => u.Code)
                .Select(u => new UomResponse(u.Id, u.Code, u.Name)).ToListAsync(ct))
            .RequirePermission(Permissions.CatalogRead);

        group.MapPost("/", async (CreateUomRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            var code = request.Code.Trim().ToUpperInvariant();
            if (await db.UnitsOfMeasure.AnyAsync(u => u.Code == code, ct))
            {
                return CatalogHelpers.Conflict("uom.code_conflict", "A UOM with this code already exists.");
            }

            var uom = UnitOfMeasure.Create(org, request.Code, request.Name);
            db.UnitsOfMeasure.Add(uom);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/uoms/{uom.Id}", new UomResponse(uom.Id, uom.Code, uom.Name));
        }).RequirePermission(Permissions.CatalogUomWrite);
    }

    private static void MapCategories(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/categories");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.Categories.OrderBy(c => c.Name)
                .Select(c => new CategoryResponse(c.Id, c.Name, c.ParentId, c.IsActive)).ToListAsync(ct))
            .RequirePermission(Permissions.CatalogRead);

        group.MapPost("/", async (CreateCategoryRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            if (request.ParentId is { } parentId && !await db.Categories.AnyAsync(c => c.Id == parentId, ct))
            {
                return CatalogHelpers.BadRequest("category.parent_not_found", "Parent category not found.");
            }

            var category = Category.Create(org, request.Name, request.ParentId);
            db.Categories.Add(category);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/categories/{category.Id}",
                new CategoryResponse(category.Id, category.Name, category.ParentId, category.IsActive));
        }).RequirePermission(Permissions.CatalogWrite);

        group.MapPatch("/{id:guid}", async (Guid id, UpdateCategoryRequest request, WarehouseDbContext db, CancellationToken ct) =>
        {
            var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (category is null)
            {
                return Results.NotFound();
            }

            if (request.ParentId is { } parentId)
            {
                if (parentId == id || await CreatesCycleAsync(db, id, parentId, ct))
                {
                    return CatalogHelpers.BadRequest("category.cycle", "Category parent would create a cycle.");
                }
            }

            category.Update(request.Name, request.ParentId);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.CatalogWrite);
    }

    private static async Task<bool> CreatesCycleAsync(WarehouseDbContext db, Guid nodeId, Guid newParentId, CancellationToken ct)
    {
        var currentId = (Guid?)newParentId;
        var guard = 0;
        while (currentId is { } id && guard++ < 1000)
        {
            if (id == nodeId)
            {
                return true;
            }

            currentId = await db.Categories.Where(c => c.Id == id).Select(c => c.ParentId).FirstOrDefaultAsync(ct);
        }

        return false;
    }

    private static void MapItems(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/items");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct, string? search = null, int page = 1, int pageSize = 50) =>
        {
            var take = pageSize is > 0 and <= 200 ? pageSize : 50;
            var skip = page > 0 ? (page - 1) * take : 0;
            var query = db.Items.AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                var upper = term.ToUpperInvariant();
                query = query.Where(i => i.Sku.Contains(upper) || EF.Functions.Like(i.NameEn, $"%{term}%"));
            }

            return query.OrderBy(i => i.Sku).Skip(skip).Take(take)
                .Select(i => new ItemListResponse(i.Id, i.Sku, i.NameEn, i.Status.ToString(),
                    i.LotTracked, i.SerialTracked, i.ExpiryTracked)).ToListAsync(ct);
        }).RequirePermission(Permissions.CatalogRead);

        group.MapGet("/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var item = await db.Items.Where(i => i.Id == id)
                .Select(i => new ItemDetailResponse(
                    i.Id, i.Sku, i.NameEn, i.NameAr, i.BaseUomId, i.CategoryId, i.Status.ToString(),
                    i.LotTracked, i.SerialTracked, i.ExpiryTracked,
                    i.Barcodes.Select(b => new BarcodeResponse(b.Id, b.Code, b.Type.ToString(), b.IsPrimary)).ToArray(),
                    i.UomConversions.Select(c => new ConversionResponse(c.UomId, c.FactorToBase)).ToArray(),
                    i.PackagingLevels.Select(p => new PackagingResponse(p.Name, p.QuantityInBase)).ToArray()))
                .FirstOrDefaultAsync(ct);
            return item is null ? Results.NotFound() : Results.Ok(item);
        }).RequirePermission(Permissions.CatalogRead);

        group.MapPost("/", async (CreateItemRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            var sku = request.Sku.Trim().ToUpperInvariant();
            if (await db.Items.AnyAsync(i => i.Sku == sku, ct))
            {
                return CatalogHelpers.Conflict("item.sku_conflict", "An item with this SKU already exists.");
            }

            if (!await db.UnitsOfMeasure.AnyAsync(u => u.Id == request.BaseUomId, ct))
            {
                return CatalogHelpers.BadRequest("item.base_uom_not_found", "Base UOM not found.");
            }

            var item = Item.Create(org, request.Sku, request.NameEn, request.NameAr, request.BaseUomId, request.CategoryId);
            db.Items.Add(item);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/items/{item.Id}", new { item.Id, item.Sku });
        }).RequirePermission(Permissions.CatalogWrite);

        group.MapPost("/{id:guid}/barcodes", async (Guid id, AddBarcodeRequest request, WarehouseDbContext db, CancellationToken ct) =>
        {
            var item = await db.Items.Include(i => i.Barcodes).FirstOrDefaultAsync(i => i.Id == id, ct);
            if (item is null)
            {
                return Results.NotFound();
            }

            var code = request.Code.Trim();
            if (await db.ItemBarcodes.AnyAsync(b => b.Code == code && b.ItemId != id, ct))
            {
                return CatalogHelpers.Conflict("item.barcode_conflict", "This barcode is already used in the organization.");
            }

            var result = item.AddBarcode(request.Code, request.Type, request.Primary);
            if (result.IsFailure)
            {
                return CatalogHelpers.Conflict(result.Error.Code, result.Error.Message);
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.CatalogWrite);

        group.MapPost("/{id:guid}/tracking-flags", async (Guid id, TrackingFlagsRequest request, WarehouseDbContext db, CancellationToken ct) =>
        {
            var item = await db.Items.FirstOrDefaultAsync(i => i.Id == id, ct);
            if (item is null)
            {
                return Results.NotFound();
            }

            // Tracking-flag lock: once any inventory movement exists for the item, its lot/serial/expiry
            // tracking cannot change (it would corrupt the ledger's assumptions). See ADR-0007/0009.
            if (await db.InventoryTransactions.AnyAsync(t => t.ItemId == id, ct))
            {
                return CatalogHelpers.Conflict("item.has_movements",
                    "Tracking flags cannot change once the item has inventory movements.");
            }

            item.SetTrackingFlags(request.LotTracked, request.SerialTracked, request.ExpiryTracked);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.CatalogItemTrackingChange);

        group.MapPut("/{id:guid}/uom-conversions", async (Guid id, ConversionResponse[] conversions, WarehouseDbContext db, CancellationToken ct) =>
        {
            var item = await db.Items.Include(i => i.UomConversions).FirstOrDefaultAsync(i => i.Id == id, ct);
            if (item is null)
            {
                return Results.NotFound();
            }

            var result = item.SetUomConversions([.. conversions.Select(c => (c.UomId, c.FactorToBase))]);
            if (result.IsFailure)
            {
                return CatalogHelpers.BadRequest(result.Error.Code, result.Error.Message);
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.CatalogUomWrite);

        group.MapPut("/{id:guid}/packaging-levels", async (Guid id, PackagingResponse[] levels, WarehouseDbContext db, CancellationToken ct) =>
        {
            var item = await db.Items.Include(i => i.PackagingLevels).FirstOrDefaultAsync(i => i.Id == id, ct);
            if (item is null)
            {
                return Results.NotFound();
            }

            var result = item.SetPackagingLevels([.. levels.Select(l => (l.Name, l.QuantityInBase))]);
            if (result.IsFailure)
            {
                return CatalogHelpers.BadRequest(result.Error.Code, result.Error.Message);
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.CatalogWrite);
    }

    private static void MapReasonCodes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/reason-codes");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.ReasonCodes.OrderBy(r => r.Code)
                .Select(r => new ReasonCodeResponse(r.Id, r.Code, r.Name, r.Type.ToString(), r.IsActive)).ToListAsync(ct))
            .RequirePermission(Permissions.CatalogRead);

        group.MapPost("/", async (CreateReasonCodeRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            var code = request.Code.Trim().ToUpperInvariant();
            if (await db.ReasonCodes.AnyAsync(r => r.Code == code, ct))
            {
                return CatalogHelpers.Conflict("reason_code.conflict", "A reason code with this code already exists.");
            }

            var reasonCode = ReasonCode.Create(org, request.Code, request.Name, request.Type);
            db.ReasonCodes.Add(reasonCode);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/reason-codes/{reasonCode.Id}",
                new ReasonCodeResponse(reasonCode.Id, reasonCode.Code, reasonCode.Name, reasonCode.Type.ToString(), reasonCode.IsActive));
        }).RequirePermission(Permissions.CatalogReasonCodeWrite);

        group.MapPatch("/{id:guid}/deactivate", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var reasonCode = await db.ReasonCodes.FirstOrDefaultAsync(r => r.Id == id, ct);
            if (reasonCode is null)
            {
                return Results.NotFound();
            }

            reasonCode.Deactivate();
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.CatalogReasonCodeWrite);
    }
}

internal static class CatalogHelpers
{
    public static IResult NoOrg() => BadRequest("no_organization_context", "The request has no organization context.");

    public static IResult BadRequest(string code, string message) =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: message,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    public static IResult Conflict(string code, string message) =>
        Results.Problem(statusCode: StatusCodes.Status409Conflict, title: message,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}

internal sealed record CreateUomRequest(string Code, string Name);
internal sealed record UomResponse(Guid Id, string Code, string Name);
internal sealed record CreateCategoryRequest(string Name, Guid? ParentId);
internal sealed record UpdateCategoryRequest(string Name, Guid? ParentId);
internal sealed record CategoryResponse(Guid Id, string Name, Guid? ParentId, bool IsActive);
internal sealed record CreateItemRequest(string Sku, string NameEn, string? NameAr, Guid BaseUomId, Guid? CategoryId);
internal sealed record ItemListResponse(Guid Id, string Sku, string NameEn, string Status, bool LotTracked, bool SerialTracked, bool ExpiryTracked);
internal sealed record ItemDetailResponse(Guid Id, string Sku, string NameEn, string? NameAr, Guid BaseUomId, Guid? CategoryId, string Status,
    bool LotTracked, bool SerialTracked, bool ExpiryTracked, BarcodeResponse[] Barcodes, ConversionResponse[] UomConversions, PackagingResponse[] PackagingLevels);
internal sealed record BarcodeResponse(Guid Id, string Code, string Type, bool IsPrimary);
internal sealed record AddBarcodeRequest(string Code, BarcodeType Type, bool Primary);
internal sealed record TrackingFlagsRequest(bool LotTracked, bool SerialTracked, bool ExpiryTracked);
internal sealed record ConversionResponse(Guid UomId, decimal FactorToBase);
internal sealed record PackagingResponse(string Name, decimal QuantityInBase);
internal sealed record CreateReasonCodeRequest(string Code, string Name, ReasonCodeType Type);
internal sealed record ReasonCodeResponse(Guid Id, string Code, string Name, string Type, bool IsActive);
