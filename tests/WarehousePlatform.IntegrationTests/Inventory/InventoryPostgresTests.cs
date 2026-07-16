using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Catalog.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Warehouses.Domain;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.IntegrationTests.Inventory;

/// <summary>
/// The two ledger guarantees that need a real PostgreSQL: true parallel-worker concurrency and the
/// database-level append-only trigger. Skipped when Docker is unavailable (they run on CI).
/// </summary>
public sealed class InventoryPostgresTests : IAsyncLifetime
{
    private static readonly Guid Org = Guid.NewGuid();
    private PostgreSqlContainer? _postgres;
    private string? _skip;

    public async ValueTask InitializeAsync()
    {
        try
        {
            _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
            await _postgres.StartAsync();
            await using var db = NewContext();
            await db.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            _skip = ex.Message;
            _postgres = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }
    }

    [Fact]
    public async Task Two_parallel_workers_cannot_both_reserve_the_last_unit()
    {
        if (_postgres is null)
        {
            Assert.Skip($"Docker unavailable: {_skip}");
            return;
        }

        var (item, wh, loc) = await SeedAsync();
        await using (var seed = NewContext())
        {
            await new MovementEngine(seed, new StubUser(), new StubClock())
                .PostMovementAsync(new PostMovementCommand(wh, item, MovementType.Receipt, null, loc, null, null, null, 1m, null, null, null, null, null), default);
        }

        // Real parallelism: two engines on two connections both try to reserve the single available unit.
        await using var ctxA = NewContext();
        await using var ctxB = NewContext();
        var reserve = new ReserveCommand(wh, item, loc, null, null, 1m, null, null);
        var results = await Task.WhenAll(
            new MovementEngine(ctxA, new StubUser(), new StubClock()).ReserveAsync(reserve, default),
            new MovementEngine(ctxB, new StubUser(), new StubClock()).ReserveAsync(reserve, default));

        Assert.Equal(1, results.Count(r => r.IsSuccess));

        await using var check = NewContext();
        var balance = await check.StockBalances.SingleAsync(b => b.ItemId == item);
        Assert.Equal(0m, balance.Available);
        Assert.Equal(1m, balance.Reserved);
        Assert.True(balance.InvariantHolds());
    }

    [Fact]
    public async Task Database_rejects_updates_to_the_ledger()
    {
        if (_postgres is null)
        {
            Assert.Skip($"Docker unavailable: {_skip}");
            return;
        }

        var (item, wh, loc) = await SeedAsync();
        await using (var seed = NewContext())
        {
            await new MovementEngine(seed, new StubUser(), new StubClock())
                .PostMovementAsync(new PostMovementCommand(wh, item, MovementType.Receipt, null, loc, null, null, null, 5m, null, null, null, null, null), default);
        }

        await using var db = NewContext();
        var ex = await Assert.ThrowsAnyAsync<Exception>(() =>
            db.Database.ExecuteSqlRawAsync("UPDATE inventory_transactions SET quantity = 999"));
        Assert.Contains("append-only", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<(Guid ItemId, Guid WarehouseId, Guid LocationId)> SeedAsync()
    {
        await using var db = NewContext();
        var uom = UnitOfMeasure.Create(Org, "EA", "Each");
        db.UnitsOfMeasure.Add(uom);
        var item = Item.Create(Org, "PG-SKU", "PG", null, uom.Id, null);
        db.Items.Add(item);
        var warehouse = Warehouse.Create(Org, "PG-WH", "Warehouse");
        db.Warehouses.Add(warehouse);
        var location = Location.Create(Org, warehouse.Id, null, "PG-L", LocationType.Storage);
        db.Locations.Add(location);
        await db.SaveChangesAsync();
        return (item.Id, warehouse.Id, location.Id);
    }

    private WarehouseDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<WarehouseDbContext>().UseNpgsql(_postgres!.GetConnectionString()).Options;
        return new WarehouseDbContext(options, new StubTenant(), new StubUser(), new StubClock());
    }

    private sealed class StubTenant : ITenantContext
    {
        public Guid? OrganizationId => Org;
        public bool HasTenant => true;
        public bool IsUnscoped => false;
    }

    private sealed class StubUser : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public string? Subject => "tester";
        public string? Issuer => "test";
        public Guid? OrganizationId => Org;
        public bool IsPlatformAdmin => false;
        public IReadOnlySet<string> Permissions => new HashSet<string>();
        public IReadOnlySet<Guid> AccessibleWarehouseIds => new HashSet<Guid>();
        public string? CorrelationId => "pg";
        public bool HasPermission(string permission) => true;
        public bool CanAccessWarehouse(Guid warehouseId) => true;
    }

    private sealed class StubClock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }
}
