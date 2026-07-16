using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Catalog.Domain;
using WarehousePlatform.Modules.Warehouses.Domain;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.IntegrationTests.Inventory;

/// <summary>
/// Drives the movement engine directly against a real (SQLite) database with a stubbed tenant/user,
/// so the ledger mechanics can be tested deterministically without HTTP or Docker.
/// </summary>
public sealed class InventoryEngineHarness : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public InventoryEngineHarness()
    {
        _connection.Open();
        using var context = NewContext(OrgA);
        context.Database.EnsureCreated();
    }

    public Guid OrgA { get; } = Guid.NewGuid();
    public Guid OrgB { get; } = Guid.NewGuid();

    public WarehouseDbContext NewContext(Guid org, string subject = "tester")
    {
        var options = new DbContextOptionsBuilder<WarehouseDbContext>().UseSqlite(_connection).Options;
        return new WarehouseDbContext(options, new StubTenant(org), new StubUser(org, subject), new StubClock());
    }

    public MovementEngine Engine(WarehouseDbContext context, Guid org) =>
        new(context, new StubUser(org, "tester"), new StubClock());

    public InventoryReconciliation Reconciliation(WarehouseDbContext context) => new(context);

    public WarehousePlatform.Persistence.Inbound.InboundService Inbound(WarehouseDbContext context, Guid org) =>
        new(context, Engine(context, org));

    /// <summary>Seeds an item (optionally tracked), a warehouse, a receiving location and a storage location.</summary>
    public async Task<(Guid ItemId, Guid WarehouseId, Guid ReceivingLocationId, Guid StorageLocationId)> SeedInboundAsync(
        Guid org, string sku, bool lotTracked = false, bool serialTracked = false)
    {
        await using var context = NewContext(org);
        var uom = UnitOfMeasure.Create(org, $"U{sku}"[..Math.Min(16, sku.Length + 1)], "Each");
        context.UnitsOfMeasure.Add(uom);
        var item = Item.Create(org, sku, sku, null, uom.Id, null);
        if (lotTracked || serialTracked)
        {
            item.SetTrackingFlags(lotTracked, serialTracked, false);
        }

        context.Items.Add(item);
        var warehouse = Warehouse.Create(org, $"WH-{sku}", "Warehouse");
        context.Warehouses.Add(warehouse);
        var receiving = Location.Create(org, warehouse.Id, null, $"DOCK-{sku}", LocationType.Receiving);
        var storage = Location.Create(org, warehouse.Id, null, $"STOR-{sku}", LocationType.Storage);
        context.Locations.AddRange(receiving, storage);
        await context.SaveChangesAsync();
        return (item.Id, warehouse.Id, receiving.Id, storage.Id);
    }

    /// <summary>Seeds an item (optionally lot/serial tracked), a warehouse and a location; returns their ids.</summary>
    public async Task<(Guid ItemId, Guid WarehouseId, Guid LocationId)> SeedAsync(
        Guid org, string sku, bool lotTracked = false, bool serialTracked = false)
    {
        await using var context = NewContext(org);
        var uom = UnitOfMeasure.Create(org, $"U{sku}"[..Math.Min(16, sku.Length + 1)], "Each");
        context.UnitsOfMeasure.Add(uom);
        var item = Item.Create(org, sku, sku, null, uom.Id, null);
        if (lotTracked || serialTracked)
        {
            item.SetTrackingFlags(lotTracked, serialTracked, false);
        }

        context.Items.Add(item);
        var warehouse = Warehouse.Create(org, $"WH-{sku}", "Warehouse");
        context.Warehouses.Add(warehouse);
        var location = Location.Create(org, warehouse.Id, null, $"L-{sku}", LocationType.Storage);
        context.Locations.Add(location);
        await context.SaveChangesAsync();
        return (item.Id, warehouse.Id, location.Id);
    }

    public void Dispose() => _connection.Dispose();

    private sealed class StubTenant(Guid org) : ITenantContext
    {
        public Guid? OrganizationId => org;
        public bool HasTenant => true;
        public bool IsUnscoped => false;
    }

    private sealed class StubUser(Guid org, string subject) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public string? Subject => subject;
        public string? Issuer => "test";
        public Guid? OrganizationId => org;
        public bool IsPlatformAdmin => false;
        public IReadOnlySet<string> Permissions => new HashSet<string>();
        public IReadOnlySet<Guid> AccessibleWarehouseIds => new HashSet<Guid>();
        public string? CorrelationId => "test-correlation";
        public bool HasPermission(string permission) => true;
        public bool CanAccessWarehouse(Guid warehouseId) => true;
    }

    private sealed class StubClock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }
}
