using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.Catalog.Domain;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.Api.Endpoints;

internal static class ImportExportEndpoints
{
    private const long MaxImportBytes = 1024 * 1024; // 1 MB
    private const int MaxRows = 5000;

    public static void MapImportExportEndpoints(this IEndpointRouteBuilder app)
    {
        // Import items from CSV (headers: sku,nameEn,baseUomCode). Bad rows are reported, not fatal.
        app.MapPost("/api/v1/imports/items", async (IFormFile file, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } org)
            {
                return CatalogHelpers.NoOrg();
            }

            if (file.Length == 0 || file.Length > MaxImportBytes)
            {
                return CatalogHelpers.BadRequest("import.size", $"File must be between 1 byte and {MaxImportBytes} bytes.");
            }

            using var reader = new StreamReader(file.OpenReadStream());
            var content = await reader.ReadToEndAsync(ct);
            var rows = Csv.Parse(content);
            if (rows.Count == 0)
            {
                return CatalogHelpers.BadRequest("import.empty", "The file has no rows.");
            }

            var uoms = await db.UnitsOfMeasure.ToDictionaryAsync(u => u.Code, u => u.Id, ct);
            var existingSkus = (await db.Items.Select(i => i.Sku).ToListAsync(ct)).ToHashSet();

            var imported = 0;
            var errors = new List<ImportRowError>();
            // row 0 is the header
            for (var r = 1; r < rows.Count && r <= MaxRows; r++)
            {
                var cells = rows[r];
                if (cells.Length < 3)
                {
                    errors.Add(new ImportRowError(r, "Expected 3 columns: sku, nameEn, baseUomCode."));
                    continue;
                }

                var sku = cells[0].Trim().ToUpperInvariant();
                var name = cells[1].Trim();
                var uomCode = cells[2].Trim().ToUpperInvariant();

                if (string.IsNullOrWhiteSpace(sku) || string.IsNullOrWhiteSpace(name))
                {
                    errors.Add(new ImportRowError(r, "SKU and name are required."));
                    continue;
                }

                if (!uoms.TryGetValue(uomCode, out var uomId))
                {
                    errors.Add(new ImportRowError(r, $"Unknown UOM '{uomCode}'."));
                    continue;
                }

                if (!existingSkus.Add(sku))
                {
                    errors.Add(new ImportRowError(r, $"Duplicate SKU '{sku}'."));
                    continue;
                }

                db.Items.Add(Item.Create(org, sku, name, null, uomId, null));
                imported++;
            }

            if (imported > 0)
            {
                await db.SaveChangesAsync(ct);
            }

            return Results.Ok(new ImportResult(imported, errors.Count, errors));
        })
            .RequirePermission(Permissions.CatalogImport)
            .DisableAntiforgery();

        // Export items as CSV (formula-injection sanitized).
        app.MapGet("/api/v1/exports/items", async (WarehouseDbContext db, CancellationToken ct) =>
        {
            var items = await db.Items.OrderBy(i => i.Sku)
                .Select(i => new { i.Sku, i.NameEn, Status = i.Status.ToString() }).ToListAsync(ct);

            var csv = Csv.Write(
                ["sku", "nameEn", "status"],
                items.Select(i => new[] { i.Sku, i.NameEn, i.Status }));

            return Results.Text(csv, "text/csv");
        }).RequirePermission(Permissions.CatalogExport);
    }
}

internal sealed record ImportRowError(int Row, string Message);
internal sealed record ImportResult(int Imported, int Failed, IReadOnlyList<ImportRowError> Errors);
