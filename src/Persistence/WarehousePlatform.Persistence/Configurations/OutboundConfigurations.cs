using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WarehousePlatform.Modules.Outbound.Domain;

namespace WarehousePlatform.Persistence.Configurations;

internal sealed class IssueOrderConfiguration : IEntityTypeConfiguration<IssueOrder>
{
    public void Configure(EntityTypeBuilder<IssueOrder> builder)
    {
        builder.ToTable("issue_orders");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Ignore(x => x.IsTransferShipment);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Reference).HasMaxLength(128);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.IssueOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class IssueOrderLineConfiguration : IEntityTypeConfiguration<IssueOrderLine>
{
    public void Configure(EntityTypeBuilder<IssueOrderLine> builder)
    {
        builder.ToTable("issue_order_lines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.AllocatedQty).HasPrecision(18, 4);
        builder.Property(x => x.PickedQty).HasPrecision(18, 4);
        builder.Property(x => x.ShippedQty).HasPrecision(18, 4);
        builder.Property(x => x.RemovalStrategy).HasConversion<string>().HasMaxLength(8);
        builder.Property(x => x.SubstituteReason).HasMaxLength(256);
        builder.Property(x => x.SubstitutedBySubject).HasMaxLength(256);
    }
}

internal sealed class AllocationConfiguration : IEntityTypeConfiguration<Allocation>
{
    public void Configure(EntityTypeBuilder<Allocation> builder)
    {
        builder.ToTable("allocations");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.PickedQty).HasPrecision(18, 4);
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.SerialNumber).HasMaxLength(128);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.IssueOrderId, x.Status });
    }
}

internal sealed class BackorderConfiguration : IEntityTypeConfiguration<Backorder>
{
    public void Configure(EntityTypeBuilder<Backorder> builder)
    {
        builder.ToTable("backorders");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
    }
}

internal sealed class PackageConfiguration : IEntityTypeConfiguration<Package>
{
    public void Configure(EntityTypeBuilder<Package> builder)
    {
        builder.ToTable("packages");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Code).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.IssueOrderId });
        builder.HasMany(x => x.Contents).WithOne().HasForeignKey(c => c.PackageId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Contents).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PackageContentConfiguration : IEntityTypeConfiguration<PackageContent>
{
    public void Configure(EntityTypeBuilder<PackageContent> builder)
    {
        builder.ToTable("package_contents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.SerialNumber).HasMaxLength(128);
    }
}

internal sealed class DispatchConfiguration : IEntityTypeConfiguration<Dispatch>
{
    public void Configure(EntityTypeBuilder<Dispatch> builder)
    {
        builder.ToTable("dispatches");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Carrier).HasMaxLength(128);
        builder.Property(x => x.TrackingReference).HasMaxLength(128);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.PodReceivedBy).HasMaxLength(256);
        builder.Property(x => x.PodNotes).HasMaxLength(512);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.IssueOrderId });
        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.DispatchId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class DispatchLineConfiguration : IEntityTypeConfiguration<DispatchLine>
{
    public void Configure(EntityTypeBuilder<DispatchLine> builder)
    {
        builder.ToTable("dispatch_lines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.SerialNumber).HasMaxLength(128);
    }
}
