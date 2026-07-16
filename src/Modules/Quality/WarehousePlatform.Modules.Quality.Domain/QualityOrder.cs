using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.Quality.Domain;

/// <summary>
/// A quality order over a quantity of (typically quarantined) stock. A sampling plan sets the sample size
/// and acceptance number; inspection records the defects found; acceptance releases the stock to Available
/// while rejection keeps it quarantined. See ADR-0012.
/// </summary>
public sealed class QualityOrder : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private QualityOrder() : base(default!) { } // EF

    private QualityOrder(Guid id, Guid organizationId, Guid warehouseId, Guid itemId, Guid locationId, string? lotNumber, decimal quantity) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ItemId = itemId;
        LocationId = locationId;
        LotNumber = lotNumber?.Trim();
        Quantity = quantity;
        Status = QualityOrderStatus.Open;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid LocationId { get; private set; }
    public string? LotNumber { get; private set; }
    public decimal Quantity { get; private set; }
    public Guid? SamplingPlanId { get; private set; }
    public int SampleSize { get; private set; }
    public int AcceptanceNumber { get; private set; }
    public int? DefectsFound { get; private set; }
    public QualityOrderStatus Status { get; private set; }
    public int Version { get; private set; }

    public static QualityOrder Create(Guid organizationId, Guid warehouseId, Guid itemId, Guid locationId, string? lotNumber, decimal quantity) =>
        new(Guid.NewGuid(), organizationId, warehouseId, itemId, locationId, lotNumber, quantity);

    public Result Sample(Guid samplingPlanId, int sampleSize, int acceptanceNumber)
    {
        if (Status != QualityOrderStatus.Open)
        {
            return Result.Failure(new Error("quality.order_not_open", "Only an open quality order can be sampled."));
        }

        SamplingPlanId = samplingPlanId;
        SampleSize = sampleSize;
        AcceptanceNumber = acceptanceNumber;
        Status = QualityOrderStatus.Sampled;
        return Result.Success();
    }

    public Result Inspect(int defectsFound)
    {
        if (Status is not (QualityOrderStatus.Sampled or QualityOrderStatus.Inspected))
        {
            return Result.Failure(new Error("quality.order_not_sampled", "Sample the order before inspecting."));
        }

        if (defectsFound < 0)
        {
            return Result.Failure(new Error("quality.defects_invalid", "Defects found cannot be negative."));
        }

        DefectsFound = defectsFound;
        Status = QualityOrderStatus.Inspected;
        return Result.Success();
    }

    /// <summary>Accepts the inspection — allowed only when defects are within the acceptance number.</summary>
    public Result Accept()
    {
        if (Status != QualityOrderStatus.Inspected)
        {
            return Result.Failure(new Error("quality.order_not_inspected", "Inspect the order before accepting."));
        }

        if (DefectsFound > AcceptanceNumber)
        {
            return Result.Failure(new Error("quality.acceptance_exceeded", "Defects exceed the acceptance number; the lot must be rejected."));
        }

        Status = QualityOrderStatus.Accepted;
        return Result.Success();
    }

    public Result Reject()
    {
        if (Status != QualityOrderStatus.Inspected)
        {
            return Result.Failure(new Error("quality.order_not_inspected", "Inspect the order before rejecting."));
        }

        Status = QualityOrderStatus.Rejected;
        return Result.Success();
    }
}

/// <summary>A reusable sampling plan: how many units to sample and how many defects are acceptable.</summary>
public sealed class SamplingPlan : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private SamplingPlan() : base(default!) { Code = null!; Name = null!; } // EF

    private SamplingPlan(Guid id, Guid organizationId, string code, string name, int sampleSize, int acceptanceNumber) : base(id)
    {
        OrganizationId = organizationId;
        Code = code;
        Name = name;
        SampleSize = sampleSize;
        AcceptanceNumber = acceptanceNumber;
    }

    public Guid OrganizationId { get; private set; }
    public string Code { get; private set; }
    public string Name { get; private set; }
    public int SampleSize { get; private set; }
    public int AcceptanceNumber { get; private set; }
    public int Version { get; private set; }

    public static SamplingPlan Create(Guid organizationId, string code, string name, int sampleSize, int acceptanceNumber) =>
        new(Guid.NewGuid(), organizationId, code.Trim().ToUpperInvariant(), name.Trim(), sampleSize, acceptanceNumber);
}

/// <summary>A rework order for quarantined stock; completion releases it back to Available for re-inspection.</summary>
public sealed class ReworkOrder : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private ReworkOrder() : base(default!) { } // EF

    private ReworkOrder(Guid id, Guid organizationId, Guid warehouseId, Guid itemId, Guid locationId, string? lotNumber, decimal quantity) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        ItemId = itemId;
        LocationId = locationId;
        LotNumber = lotNumber?.Trim();
        Quantity = quantity;
        Status = ReworkStatus.Open;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid LocationId { get; private set; }
    public string? LotNumber { get; private set; }
    public decimal Quantity { get; private set; }
    public ReworkStatus Status { get; private set; }
    public int Version { get; private set; }

    public static ReworkOrder Create(Guid organizationId, Guid warehouseId, Guid itemId, Guid locationId, string? lotNumber, decimal quantity) =>
        new(Guid.NewGuid(), organizationId, warehouseId, itemId, locationId, lotNumber, quantity);

    public Result Complete()
    {
        if (Status != ReworkStatus.Open)
        {
            return Result.Failure(new Error("quality.rework_not_open", "Only an open rework order can be completed."));
        }

        Status = ReworkStatus.Completed;
        return Result.Success();
    }
}
