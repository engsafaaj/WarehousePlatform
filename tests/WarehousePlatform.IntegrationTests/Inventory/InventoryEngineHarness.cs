using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Catalog.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Warehouses.Domain;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.InternalOperations;
using WarehousePlatform.Persistence.Inventory;
using WarehousePlatform.Persistence.Outbound;
using WarehousePlatform.Persistence.Integrations;
using WarehousePlatform.Persistence.Quality;
using WarehousePlatform.Persistence.Replenishment;
using WarehousePlatform.Persistence.Reporting;
using WarehousePlatform.Persistence.Returns;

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

    public InternalOperationsService InternalOps(WarehouseDbContext context, Guid org) =>
        new(context, Engine(context, org), new StubUser(org, "tester"));

    public OutboundService Outbound(WarehouseDbContext context, Guid org, string subject = "tester") =>
        new(context, Engine(context, org), new StubUser(org, subject), new StubClock());

    public ReturnsService Returns(WarehouseDbContext context, Guid org) => new(context, Engine(context, org));

    public QualityService Quality(WarehouseDbContext context, Guid org) => new(context, Engine(context, org), new StubClock());

    public ReplenishmentService Replenishment(WarehouseDbContext context, Guid org) => new(context, new StubUser(org, "tester"));

    public ReportingService Reporting(WarehouseDbContext context) => new(context);

    public IntegrationsService Integrations(WarehouseDbContext context, Guid org) => new(context, new StubUser(org, "tester"), new StubClock());

    /// <summary>Issues bulk (non-serial) stock out through the engine.</summary>
    public async Task IssueAsync(Guid org, Guid warehouseId, Guid itemId, Guid locationId, decimal quantity)
    {
        await using var context = NewContext(org);
        var result = await Engine(context, org).PostMovementAsync(new PostMovementCommand(
            warehouseId, itemId, MovementType.Issue, locationId, null, null, null, null, quantity, null, null,
            "Seed", null, null), default);
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Seed issue failed: {result.Error.Code}");
        }
    }

    /// <summary>Issues a single serialized unit out (so it can later be returned).</summary>
    public async Task IssueSerialAsync(Guid org, Guid warehouseId, Guid itemId, Guid locationId, string serialNumber)
    {
        await using var context = NewContext(org);
        var result = await Engine(context, org).PostMovementAsync(new PostMovementCommand(
            warehouseId, itemId, MovementType.Issue, locationId, null, null, null, serialNumber, 1m, null, null,
            "Seed", null, null), default);
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Seed serial issue failed: {result.Error.Code}");
        }
    }

    /// <summary>Receives stock and then quarantines it, so a scenario starts with Quarantined stock.</summary>
    public async Task QuarantineStockAsync(Guid org, Guid warehouseId, Guid itemId, Guid locationId, decimal quantity, string? lot = null)
    {
        await ReceiveAsync(org, warehouseId, itemId, locationId, quantity, lot);
        await using var context = NewContext(org);
        var result = await Engine(context, org).PostMovementAsync(new PostMovementCommand(
            warehouseId, itemId, MovementType.Quarantine, null, locationId, lot, null, null, quantity, null, null,
            "Seed", null, null), default);
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Seed quarantine failed: {result.Error.Code}");
        }
    }

    /// <summary>Adds a warehouse and returns its id.</summary>
    public async Task<Guid> AddWarehouseAsync(Guid org, string code)
    {
        await using var context = NewContext(org);
        var warehouse = Warehouse.Create(org, code, code);
        context.Warehouses.Add(warehouse);
        await context.SaveChangesAsync();
        return warehouse.Id;
    }

    /// <summary>Adds a location of the given type to a warehouse and returns its id.</summary>
    public async Task<Guid> AddLocationAsync(Guid org, Guid warehouseId, string code, LocationType type)
    {
        await using var context = NewContext(org);
        var location = Location.Create(org, warehouseId, null, code, type);
        context.Locations.Add(location);
        await context.SaveChangesAsync();
        return location.Id;
    }

    /// <summary>Posts stock into a location through the engine so a scenario starts with on-hand.</summary>
    public async Task ReceiveAsync(Guid org, Guid warehouseId, Guid itemId, Guid locationId, decimal quantity, string? lot = null, DateOnly? expiry = null)
    {
        await using var context = NewContext(org);
        var result = await Engine(context, org).PostMovementAsync(new PostMovementCommand(
            warehouseId, itemId, MovementType.Receipt, null, locationId, lot, expiry, null, quantity, null, null,
            "Seed", null, null), default);
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Seed receipt failed: {result.Error.Code}");
        }
    }

    /// <summary>Receives a single serialized unit into a location.</summary>
    public async Task ReceiveSerialAsync(Guid org, Guid warehouseId, Guid itemId, Guid locationId, string serialNumber)
    {
        await using var context = NewContext(org);
        var result = await Engine(context, org).PostMovementAsync(new PostMovementCommand(
            warehouseId, itemId, MovementType.Receipt, null, locationId, null, null, serialNumber, 1m, null, null,
            "Seed", null, null), default);
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Seed serial receipt failed: {result.Error.Code}");
        }
    }

    /// <summary>Sets the per-warehouse negative-stock policy / approval threshold used by internal ops.</summary>
    public async Task SetWarehousePolicyAsync(Guid org, Guid warehouseId, bool allowNegative, decimal approvalThreshold)
    {
        await using var context = NewContext(org);
        var warehouse = await context.Warehouses.FirstAsync(w => w.Id == warehouseId);
        warehouse.SetNegativeStockPolicy(allowNegative);
        warehouse.SetApprovalThreshold(approvalThreshold);
        await context.SaveChangesAsync();
    }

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
