using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WarehousePlatform.Modules.Catalog.Domain;

namespace WarehousePlatform.Persistence.Configurations;

internal sealed class UnitOfMeasureConfiguration : IEntityTypeConfiguration<UnitOfMeasure>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasure> builder)
    {
        builder.ToTable("units_of_measure");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Code).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.Code }).IsUnique();
    }
}

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Name).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.ParentId });
    }
}

internal sealed class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ToTable("items");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Sku).HasMaxLength(64).IsRequired();
        builder.Property(x => x.NameEn).HasMaxLength(512).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(512);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.StorageConditions).HasMaxLength(256);
        builder.Property(x => x.HazardClass).HasMaxLength(64);
        builder.Property(x => x.AbcClass).HasMaxLength(4);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.Sku }).IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.CategoryId });

        builder.HasMany(x => x.Barcodes).WithOne().HasForeignKey(b => b.ItemId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Barcodes).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.UomConversions).WithOne().HasForeignKey(c => c.ItemId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.UomConversions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.PackagingLevels).WithOne().HasForeignKey(p => p.ItemId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.PackagingLevels).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ItemBarcodeConfiguration : IEntityTypeConfiguration<ItemBarcode>
{
    public void Configure(EntityTypeBuilder<ItemBarcode> builder)
    {
        builder.ToTable("item_barcodes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(x => new { x.OrganizationId, x.Code }).IsUnique();
    }
}

internal sealed class ItemUomConversionConfiguration : IEntityTypeConfiguration<ItemUomConversion>
{
    public void Configure(EntityTypeBuilder<ItemUomConversion> builder)
    {
        builder.ToTable("item_uom_conversions");
        builder.HasKey(x => new { x.ItemId, x.UomId });
        builder.Property(x => x.FactorToBase).HasPrecision(18, 6);
    }
}

internal sealed class ItemPackagingLevelConfiguration : IEntityTypeConfiguration<ItemPackagingLevel>
{
    public void Configure(EntityTypeBuilder<ItemPackagingLevel> builder)
    {
        builder.ToTable("item_packaging_levels");
        builder.HasKey(x => new { x.ItemId, x.Name });
        builder.Property(x => x.Name).HasMaxLength(64);
        builder.Property(x => x.QuantityInBase).HasPrecision(18, 6);
    }
}

internal sealed class ReasonCodeConfiguration : IEntityTypeConfiguration<ReasonCode>
{
    public void Configure(EntityTypeBuilder<ReasonCode> builder)
    {
        builder.ToTable("reason_codes");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.Code }).IsUnique();
    }
}
