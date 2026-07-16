using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WarehousePlatform.Modules.Inventory.Domain;

namespace WarehousePlatform.Persistence.Configurations;

internal sealed class InventoryTransactionConfiguration : IEntityTypeConfiguration<InventoryTransaction>
{
    public void Configure(EntityTypeBuilder<InventoryTransaction> builder)
    {
        builder.ToTable("inventory_transactions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MovementType).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.StatusFrom).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.StatusTo).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.UnitCost).HasPrecision(18, 6);
        builder.Property(x => x.DocumentType).HasMaxLength(64);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(128);
        builder.Property(x => x.CorrelationId).HasMaxLength(64);
        builder.Property(x => x.PostedBy).HasMaxLength(256).IsRequired();
        builder.HasIndex(x => new { x.OrganizationId, x.ItemId, x.OccurredAtUtc });
        builder.HasIndex(x => new { x.DocumentType, x.DocumentId });
        builder.HasIndex(x => x.LotId);
        builder.HasIndex(x => x.SerialId);
        builder.HasIndex(x => x.ReversesTransactionId);
    }
}

internal sealed class StockBalanceConfiguration : IEntityTypeConfiguration<StockBalance>
{
    public void Configure(EntityTypeBuilder<StockBalance> builder)
    {
        builder.ToTable("stock_balances", t =>
        {
            t.HasCheckConstraint("ck_stock_balances_non_negative",
                "on_hand >= 0 AND available >= 0 AND reserved >= 0 AND blocked >= 0 AND quarantined >= 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OnHand).HasPrecision(18, 4);
        builder.Property(x => x.Available).HasPrecision(18, 4);
        builder.Property(x => x.Reserved).HasPrecision(18, 4);
        builder.Property(x => x.Blocked).HasPrecision(18, 4);
        builder.Property(x => x.Quarantined).HasPrecision(18, 4);
        builder.Property(x => x.Version).IsConcurrencyToken();
        // StockKey uniqueness. lot_id/serial_id are nullable — unique index treats nulls as distinct
        // on both providers here; the movement engine resolves the single row per key.
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.ItemId, x.LocationId, x.LotId, x.SerialId }).IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.ItemId });
    }
}

internal sealed class LotConfiguration : IEntityTypeConfiguration<Lot>
{
    public void Configure(EntityTypeBuilder<Lot> builder)
    {
        builder.ToTable("lots");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LotNumber).HasMaxLength(64).IsRequired();
        builder.Property(x => x.SupplierRef).HasMaxLength(128);
        builder.HasIndex(x => new { x.OrganizationId, x.ItemId, x.LotNumber }).IsUnique();
        builder.HasIndex(x => new { x.ItemId, x.ExpiryDate });
    }
}

internal sealed class SerialUnitConfiguration : IEntityTypeConfiguration<SerialUnit>
{
    public void Configure(EntityTypeBuilder<SerialUnit> builder)
    {
        builder.ToTable("serial_units");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SerialNumber).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.ItemId, x.SerialNumber }).IsUnique();
    }
}

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("reservations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.DocumentRef).HasMaxLength(128);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.ItemId, x.Status });
    }
}

internal sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("idempotency_keys");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Key).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Operation).HasMaxLength(64).IsRequired();
        builder.Property(x => x.RequestHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.ResponseSnapshot).IsRequired();
        builder.HasIndex(x => new { x.OrganizationId, x.Operation, x.Key }).IsUnique();
    }
}
