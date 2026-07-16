using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WarehousePlatform.Modules.Inbound.Domain;

namespace WarehousePlatform.Persistence.Configurations;

internal sealed class ExpectedReceiptConfiguration : IEntityTypeConfiguration<ExpectedReceipt>
{
    public void Configure(EntityTypeBuilder<ExpectedReceipt> builder)
    {
        builder.ToTable("expected_receipts");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.SupplierRef).HasMaxLength(128);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.ExpectedReceiptId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ExpectedReceiptLineConfiguration : IEntityTypeConfiguration<ExpectedReceiptLine>
{
    public void Configure(EntityTypeBuilder<ExpectedReceiptLine> builder)
    {
        builder.ToTable("expected_receipt_lines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ExpectedQty).HasPrecision(18, 4);
        builder.Property(x => x.ReceivedQty).HasPrecision(18, 4);
        builder.Property(x => x.UnderTolerance).HasPrecision(9, 4);
        builder.Property(x => x.OverTolerance).HasPrecision(9, 4);
    }
}

internal sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        builder.ToTable("goods_receipts");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
        builder.HasIndex(x => x.ExpectedReceiptId);
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptLine> builder)
    {
        builder.ToTable("goods_receipt_lines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.SerialNumber).HasMaxLength(128);
    }
}

internal sealed class PutawayTaskConfiguration : IEntityTypeConfiguration<PutawayTask>
{
    public void Configure(EntityTypeBuilder<PutawayTask> builder)
    {
        builder.ToTable("putaway_tasks");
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
