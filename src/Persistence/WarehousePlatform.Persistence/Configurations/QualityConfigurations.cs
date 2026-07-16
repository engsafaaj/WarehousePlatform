using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WarehousePlatform.Modules.Quality.Domain;

namespace WarehousePlatform.Persistence.Configurations;

internal sealed class QualityOrderConfiguration : IEntityTypeConfiguration<QualityOrder>
{
    public void Configure(EntityTypeBuilder<QualityOrder> builder)
    {
        builder.ToTable("quality_orders");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
    }
}

internal sealed class SamplingPlanConfiguration : IEntityTypeConfiguration<SamplingPlan>
{
    public void Configure(EntityTypeBuilder<SamplingPlan> builder)
    {
        builder.ToTable("sampling_plans");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.Code }).IsUnique();
    }
}

internal sealed class ReworkOrderConfiguration : IEntityTypeConfiguration<ReworkOrder>
{
    public void Configure(EntityTypeBuilder<ReworkOrder> builder)
    {
        builder.ToTable("rework_orders");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.OrganizationId, x.WarehouseId, x.Status });
    }
}
