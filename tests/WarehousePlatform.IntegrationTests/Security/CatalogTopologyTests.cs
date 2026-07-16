using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.IntegrationTests.Security;

public class CatalogTopologyTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    private HttpClient Admin() => Client(TestAuth.Token("user-a", factory.OrgAId, permissions: Permissions.All));

    private HttpClient Client(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<Guid> CreateUomAsync(HttpClient client, string code)
    {
        var response = await client.PostAsJsonAsync("/api/v1/uoms", new { code, name = code });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UomDto>())!.Id;
    }

    private static async Task<Guid> CreateItemAsync(HttpClient client, string sku, Guid uomId)
    {
        var response = await client.PostAsJsonAsync("/api/v1/items", new { sku, nameEn = sku, nameAr = (string?)null, baseUomId = uomId, categoryId = (Guid?)null });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<IdDto>();
        return body!.Id;
    }

    // ---- Catalog ----

    [Fact]
    public async Task Duplicate_sku_is_conflict()
    {
        var client = Admin();
        var uom = await CreateUomAsync(client, "EA1");
        await CreateItemAsync(client, "DUP-SKU", uom);

        var second = await client.PostAsJsonAsync("/api/v1/items", new { sku = "DUP-SKU", nameEn = "x", nameAr = (string?)null, baseUomId = uom, categoryId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Duplicate_barcode_across_items_is_conflict()
    {
        var client = Admin();
        var uom = await CreateUomAsync(client, "EA2");
        var item1 = await CreateItemAsync(client, "BC-ITEM-1", uom);
        var item2 = await CreateItemAsync(client, "BC-ITEM-2", uom);

        (await client.PostAsJsonAsync($"/api/v1/items/{item1}/barcodes", new { code = "SHARED-BC", type = "Ean13", primary = true })).EnsureSuccessStatusCode();
        var dup = await client.PostAsJsonAsync($"/api/v1/items/{item2}/barcodes", new { code = "SHARED-BC", type = "Ean13", primary = true });

        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    public async Task Uom_conversions_valid_resolve_and_invalid_are_rejected()
    {
        var client = Admin();
        var baseUom = await CreateUomAsync(client, "EA3");
        var box = await CreateUomAsync(client, "BOX3");
        var item = await CreateItemAsync(client, "UOM-ITEM", baseUom);

        var ok = await client.PutAsJsonAsync($"/api/v1/items/{item}/uom-conversions", new[] { new { uomId = box, factorToBase = 12m } });
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);

        var badFactor = await client.PutAsJsonAsync($"/api/v1/items/{item}/uom-conversions", new[] { new { uomId = box, factorToBase = 0m } });
        Assert.Equal(HttpStatusCode.BadRequest, badFactor.StatusCode);

        var baseConversion = await client.PutAsJsonAsync($"/api/v1/items/{item}/uom-conversions", new[] { new { uomId = baseUom, factorToBase = 2m } });
        Assert.Equal(HttpStatusCode.BadRequest, baseConversion.StatusCode);
    }

    [Fact]
    public async Task Tracking_flag_change_requires_dedicated_permission()
    {
        var admin = Admin();
        var uom = await CreateUomAsync(admin, "EA4");
        var item = await CreateItemAsync(admin, "TRACK-ITEM", uom);

        // Without the tracking permission → 403.
        var forbidden = await Client(TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.CatalogWrite]))
            .PostAsJsonAsync($"/api/v1/items/{item}/tracking-flags", new { lotTracked = false, serialTracked = true, expiryTracked = false });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // With it (no movements exist yet) → succeeds.
        var ok = await admin.PostAsJsonAsync($"/api/v1/items/{item}/tracking-flags", new { lotTracked = false, serialTracked = true, expiryTracked = false });
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
    }

    [Fact]
    public async Task Category_cycle_is_rejected()
    {
        var client = Admin();
        var a = (await (await client.PostAsJsonAsync("/api/v1/categories", new { name = "A", parentId = (Guid?)null })).Content.ReadFromJsonAsync<CategoryDto>())!;
        var b = (await (await client.PostAsJsonAsync("/api/v1/categories", new { name = "B", parentId = (Guid?)a.Id })).Content.ReadFromJsonAsync<CategoryDto>())!;

        // Make A a child of B → cycle.
        var cycle = await client.PatchAsJsonAsync($"/api/v1/categories/{a.Id}", new { name = "A", parentId = (Guid?)b.Id });
        Assert.Equal(HttpStatusCode.BadRequest, cycle.StatusCode);
    }

    [Fact]
    public async Task Item_write_without_permission_is_forbidden()
    {
        var uom = await CreateUomAsync(Admin(), "EA5");
        var response = await Client(TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.CatalogRead]))
            .PostAsJsonAsync("/api/v1/items", new { sku = "NOPE", nameEn = "x", nameAr = (string?)null, baseUomId = uom, categoryId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---- Topology ----

    [Fact]
    public async Task Duplicate_location_code_in_warehouse_is_conflict()
    {
        var admin = Admin();
        var warehouseId = await CreateWarehouseAsync(admin, "WH-LOC");
        var scoped = Client(TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.WarehouseTopologyWrite], warehouseIds: [warehouseId]));

        (await scoped.PostAsJsonAsync($"/api/v1/warehouses/{warehouseId}/locations", new { code = "A-01", type = "Storage", zoneId = (Guid?)null })).EnsureSuccessStatusCode();
        var dup = await scoped.PostAsJsonAsync($"/api/v1/warehouses/{warehouseId}/locations", new { code = "A-01", type = "Pick", zoneId = (Guid?)null });

        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    public async Task Topology_write_requires_warehouse_scope()
    {
        var admin = Admin();
        var warehouseId = await CreateWarehouseAsync(admin, "WH-SCOPE");

        // Has topology.write but no access to this warehouse → 403.
        var noScope = Client(TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.WarehouseTopologyWrite]));
        var forbidden = await noScope.PostAsJsonAsync($"/api/v1/warehouses/{warehouseId}/zones", new { code = "Z1", name = "Zone 1" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // With warehouse scope → allowed.
        var scoped = Client(TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.WarehouseTopologyWrite], warehouseIds: [warehouseId]));
        var ok = await scoped.PostAsJsonAsync($"/api/v1/warehouses/{warehouseId}/zones", new { code = "Z1", name = "Zone 1" });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
    }

    private static async Task<Guid> CreateWarehouseAsync(HttpClient client, string code)
    {
        var response = await client.PostAsJsonAsync("/api/v1/warehouses", new { code, name = code });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WarehouseDto>())!.Id;
    }

    // ---- Import / Export ----

    [Fact]
    public async Task Import_reports_bad_rows_without_aborting()
    {
        var client = Admin();
        await CreateUomAsync(client, "PC");

        var csv = "sku,nameEn,baseUomCode\nIMP-1,Widget,PC\nIMP-2,,PC\nIMP-3,Gadget,NOPE\nIMP-4,Gizmo,PC\n";
        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        content.Add(fileContent, "file", "items.csv");

        var response = await client.PostAsync("/api/v1/imports/items", content);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportDto>();

        Assert.Equal(2, result!.Imported);  // IMP-1, IMP-4
        Assert.Equal(2, result.Failed);     // IMP-2 (no name), IMP-3 (bad uom)
    }

    [Fact]
    public async Task Export_sanitizes_formula_injection()
    {
        var client = Admin();
        var uom = await CreateUomAsync(client, "EA6");
        await CreateItemAsync(client, "=DANGER", uom);

        var csv = await client.GetStringAsync("/api/v1/exports/items");
        Assert.Contains("'=DANGER", csv);
    }

    // ---- Tenant isolation ----

    [Fact]
    public async Task Catalog_is_tenant_isolated()
    {
        var uomA = await CreateUomAsync(Admin(), "ISO");
        await CreateItemAsync(Admin(), "ISO-ITEM", uomA);

        var orgBItems = await Client(TestAuth.Token("user-b", factory.OrgBId, permissions: [Permissions.CatalogRead]))
            .GetFromJsonAsync<ItemDto[]>("/api/v1/items");
        Assert.DoesNotContain(orgBItems!, i => i.Sku == "ISO-ITEM");
    }

    private sealed record UomDto(Guid Id, string Code, string Name);
    private sealed record IdDto(Guid Id, string Sku);
    private sealed record CategoryDto(Guid Id, string Name, Guid? ParentId, bool IsActive);
    private sealed record WarehouseDto(Guid Id, string Code, string Name, bool IsActive);
    private sealed record ImportDto(int Imported, int Failed);
    private sealed record ItemDto(Guid Id, string Sku, string NameEn, string Status, bool LotTracked, bool SerialTracked, bool ExpiryTracked);
}
