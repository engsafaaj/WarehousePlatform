using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WarehousePlatform.Modules.InternalOperations.Domain;

namespace WarehousePlatform.Persistence.Configurations;

internal sealed class RelocationTaskConfiguration : IEntityTypeConfiguration<RelocationTask>
{
    public void Configure(EntityTypeBuilder<RelocationTask> builder)
    {
        builder.ToTable("relocation_tasks");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.SerialNumber).HasMaxLength(128);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
    }
}

internal sealed class WarehouseTransferConfiguration : IEntityTypeConfiguration<WarehouseTransfer>
{
    public void Configure(EntityTypeBuilder<WarehouseTransfer> builder)
    {
        builder.ToTable("warehouse_transfers");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.RequestedBySubject).HasMaxLength(256).IsRequired();
        builder.Property(x => x.ApprovedBySubject).HasMaxLength(256);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.Status });
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.WarehouseTransferId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class WarehouseTransferLineConfiguration : IEntityTypeConfiguration<WarehouseTransferLine>
{
    public void Configure(EntityTypeBuilder<WarehouseTransferLine> builder)
    {
        builder.ToTable("warehouse_transfer_lines");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.InTransitQty);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.ShippedQty).HasPrecision(18, 4);
        builder.Property(x => x.ReceivedQty).HasPrecision(18, 4);
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.SerialNumber).HasMaxLength(128);
    }
}

internal sealed class StockAdjustmentConfiguration : IEntityTypeConfiguration<StockAdjustment>
{
    public void Configure(EntityTypeBuilder<StockAdjustment> builder)
    {
        builder.ToTable("stock_adjustments");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Ignore(x => x.TotalAbsoluteQuantity);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.RequestedBySubject).HasMaxLength(256).IsRequired();
        builder.Property(x => x.ApprovedBySubject).HasMaxLength(256);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.StockAdjustmentId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class StockAdjustmentLineConfiguration : IEntityTypeConfiguration<StockAdjustmentLine>
{
    public void Configure(EntityTypeBuilder<StockAdjustmentLine> builder)
    {
        builder.ToTable("stock_adjustment_lines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Delta).HasPrecision(18, 4);
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.SerialNumber).HasMaxLength(128);
    }
}

internal sealed class ScrapOrderConfiguration : IEntityTypeConfiguration<ScrapOrder>
{
    public void Configure(EntityTypeBuilder<ScrapOrder> builder)
    {
        builder.ToTable("scrap_orders");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.SerialNumber).HasMaxLength(128);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.RequestedBySubject).HasMaxLength(256).IsRequired();
        builder.Property(x => x.ApprovedBySubject).HasMaxLength(256);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
    }
}

internal sealed class StockCountConfiguration : IEntityTypeConfiguration<StockCount>
{
    public void Configure(EntityTypeBuilder<StockCount> builder)
    {
        builder.ToTable("stock_counts");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.StockCountId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class StockCountLineConfiguration : IEntityTypeConfiguration<StockCountLine>
{
    public void Configure(EntityTypeBuilder<StockCountLine> builder)
    {
        builder.ToTable("stock_count_lines");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.Variance);
        builder.Property(x => x.SystemQty).HasPrecision(18, 4);
        builder.Property(x => x.CountedQty).HasPrecision(18, 4);
    }
}

internal sealed class ReplenishmentTaskConfiguration : IEntityTypeConfiguration<ReplenishmentTask>
{
    public void Configure(EntityTypeBuilder<ReplenishmentTask> builder)
    {
        builder.ToTable("replenishment_tasks");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
    }
}
