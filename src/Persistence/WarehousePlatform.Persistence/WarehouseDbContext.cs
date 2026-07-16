using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Audit.Domain;
using WarehousePlatform.Modules.Catalog.Domain;
using WarehousePlatform.Modules.IdentityAccess.Domain;
using WarehousePlatform.Modules.Inbound.Domain;
using WarehousePlatform.Modules.InternalOperations.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Organizations.Domain;
using WarehousePlatform.Modules.Outbound.Domain;
using WarehousePlatform.Modules.Integrations.Domain;
using WarehousePlatform.Modules.Quality.Domain;
using WarehousePlatform.Modules.Replenishment.Domain;
using WarehousePlatform.Modules.Returns.Domain;
using WarehousePlatform.Modules.Warehouses.Domain;

namespace WarehousePlatform.Persistence;

/// <summary>
/// The application DbContext. Enforces three cross-cutting rules centrally:
/// tenant isolation (global query filter on every <see cref="ITenantOwned"/> entity),
/// optimistic concurrency (auto-incremented <see cref="IConcurrencyVersioned.Version"/> token),
/// and an immutable audit trail written in the same transaction as the change it records.
/// </summary>
public sealed class WarehouseDbContext(
    DbContextOptions<WarehouseDbContext> options,
    ITenantContext tenant,
    ICurrentUser currentUser,
    IClock clock) : DbContext(options)
{
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<UserWarehouseAccess> UserWarehouseAccess => Set<UserWarehouseAccess>();
    public DbSet<ServiceClient> ServiceClients => Set<ServiceClient>();
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    // Catalog (PHASE-03)
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<ItemBarcode> ItemBarcodes => Set<ItemBarcode>();
    public DbSet<ReasonCode> ReasonCodes => Set<ReasonCode>();

    // Warehouse topology (PHASE-03)
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Zone> Zones => Set<Zone>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Dock> Docks => Set<Dock>();

    // Inventory ledger (PHASE-04)
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<Lot> Lots => Set<Lot>();
    public DbSet<SerialUnit> SerialUnits => Set<SerialUnit>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    // Inbound & putaway (PHASE-05)
    public DbSet<ExpectedReceipt> ExpectedReceipts => Set<ExpectedReceipt>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<PutawayTask> PutawayTasks => Set<PutawayTask>();

    // Internal operations (PHASE-06)
    public DbSet<RelocationTask> RelocationTasks => Set<RelocationTask>();
    public DbSet<WarehouseTransfer> WarehouseTransfers => Set<WarehouseTransfer>();
    public DbSet<StockAdjustment> StockAdjustments => Set<StockAdjustment>();
    public DbSet<ScrapOrder> ScrapOrders => Set<ScrapOrder>();
    public DbSet<StockCount> StockCounts => Set<StockCount>();
    public DbSet<ReplenishmentTask> ReplenishmentTasks => Set<ReplenishmentTask>();

    // Outbound (PHASE-07)
    public DbSet<IssueOrder> IssueOrders => Set<IssueOrder>();
    public DbSet<Allocation> Allocations => Set<Allocation>();
    public DbSet<Backorder> Backorders => Set<Backorder>();
    public DbSet<Package> Packages => Set<Package>();
    public DbSet<Dispatch> Dispatches => Set<Dispatch>();

    // Returns & quality (PHASE-08)
    public DbSet<ReturnOrder> ReturnOrders => Set<ReturnOrder>();
    public DbSet<Rma> Rmas => Set<Rma>();
    public DbSet<QualityOrder> QualityOrders => Set<QualityOrder>();
    public DbSet<SamplingPlan> SamplingPlans => Set<SamplingPlan>();
    public DbSet<ReworkOrder> ReworkOrders => Set<ReworkOrder>();

    // Replenishment & integrations (PHASE-09)
    public DbSet<ReorderRule> ReorderRules => Set<ReorderRule>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();
    public DbSet<WebhookDelivery> WebhookDeliveries => Set<WebhookDelivery>();

    // Referenced by the global query filter; evaluated by EF per query, not baked into the model.
    private bool TenantFilterBypassed => tenant.IsUnscoped;
    private Guid CurrentTenantId => tenant.OrganizationId ?? Guid.Empty;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WarehouseDbContext).Assembly);

        // snake_case column names (tables named explicitly in configurations).
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }

            // Guid keys are generated in the domain factories, never by the store. Telling EF this
            // keeps new child entities (added via a navigation) classified as inserts, not updates.
            var idProperty = entityType.FindProperty("Id");
            if (idProperty is not null && idProperty.ClrType == typeof(Guid))
            {
                idProperty.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
            }
        }

        // SQLite (used only by tests) cannot ORDER BY DateTimeOffset; store it as ticks there.
        // PostgreSQL (production) maps DateTimeOffset to timestamptz natively — no conversion.
        if (Database.ProviderName?.Contains("Sqlite", StringComparison.Ordinal) == true)
        {
            var converter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, long>(
                v => v.UtcTicks, v => new DateTimeOffset(v, TimeSpan.Zero));
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties().Where(p => p.ClrType == typeof(DateTimeOffset)))
                {
                    property.SetValueConverter(converter);
                }
            }
        }

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType))
            {
                typeof(WarehouseDbContext)
                    .GetMethod(nameof(ApplyTenantFilter), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                    .MakeGenericMethod(entityType.ClrType)
                    .Invoke(this, [modelBuilder]);
            }
        }
    }

    private void ApplyTenantFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, ITenantOwned
    {
        Expression<Func<TEntity, bool>> filter =
            e => TenantFilterBypassed || e.OrganizationId == CurrentTenantId;
        modelBuilder.Entity<TEntity>().HasQueryFilter(filter);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyPreSaveRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyPreSaveRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyPreSaveRules()
    {
        // Audit log is insert-only.
        foreach (var entry in ChangeTracker.Entries<AuditLogEntry>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException("Audit log entries are immutable and cannot be modified or deleted.");
            }
        }

        // Inventory ledger is append-only (also enforced by a DB trigger on PostgreSQL).
        foreach (var entry in ChangeTracker.Entries<InventoryTransaction>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException("Inventory ledger entries are immutable; correct stock by appending reversing movements.");
            }
        }

        // Optimistic-concurrency token: bump on update.
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Modified && entry.Entity is IConcurrencyVersioned)
            {
                var current = (int)(entry.Property(nameof(IConcurrencyVersioned.Version)).CurrentValue ?? 0);
                entry.Property(nameof(IConcurrencyVersioned.Version)).CurrentValue = current + 1;
            }
        }

        // Immutable audit trail for every auditable change, same transaction.
        var now = clock.UtcNow;
        var pending = new List<AuditLogEntry>();
        foreach (var entry in ChangeTracker.Entries<IAuditable>())
        {
            var action = entry.State switch
            {
                EntityState.Added => AuditAction.Created,
                EntityState.Modified => AuditAction.Updated,
                EntityState.Deleted => AuditAction.Deleted,
                _ => (AuditAction?)null,
            };
            if (action is null)
            {
                continue;
            }

            pending.Add(AuditLogEntry.Record(
                organizationId: ResolveOrganizationId(entry),
                actorSubject: currentUser.Subject ?? "system",
                actorUserId: null,
                action: action.Value,
                entityType: entry.Entity.GetType().Name,
                entityId: GetEntityId(entry),
                summary: null,
                correlationId: currentUser.CorrelationId,
                occurredAtUtc: now));
        }

        if (pending.Count > 0)
        {
            AuditLog.AddRange(pending);
        }
    }

    private Guid? ResolveOrganizationId(EntityEntry entry) => entry.Entity switch
    {
        ITenantOwned owned => owned.OrganizationId,
        Organization org => org.Id,
        _ => currentUser.OrganizationId,
    };

    private static string GetEntityId(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key is null)
        {
            return string.Empty;
        }

        return string.Join(':', key.Properties.Select(p => entry.Property(p.Name).CurrentValue?.ToString()));
    }

    private static string ToSnakeCase(string name)
    {
        var builder = new System.Text.StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c) && i > 0 && !char.IsUpper(name[i - 1]))
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }
}
