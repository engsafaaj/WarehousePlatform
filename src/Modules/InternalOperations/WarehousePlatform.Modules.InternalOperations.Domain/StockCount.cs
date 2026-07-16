using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.InternalOperations.Domain;

/// <summary>
/// A stock count — either a partial recurring <see cref="CountKind.Cycle"/> count or a full
/// <see cref="CountKind.Physical"/> inventory (which adds a freeze step). Each line snapshots the system
/// quantity; counting records the counted quantity; variance = counted − system. Posting applies an
/// <c>Adjust</c> movement per non-zero variance through the engine. A blind count hides the system
/// quantity from the counter. See ADR-0010.
/// </summary>
public sealed class StockCount : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<StockCountLine> _lines = [];

    private StockCount() : base(default!) { } // EF

    private StockCount(Guid id, Guid organizationId, Guid warehouseId, CountKind kind, bool blind) : base(id)
    {
        OrganizationId = organizationId;
        WarehouseId = warehouseId;
        Kind = kind;
        Blind = blind;
        Status = CountStatus.Open;
    }

    public Guid OrganizationId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public CountKind Kind { get; private set; }
    public bool Blind { get; private set; }
    public CountStatus Status { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyCollection<StockCountLine> Lines => _lines.AsReadOnly();

    public static StockCount Create(Guid organizationId, Guid warehouseId, CountKind kind, bool blind) =>
        new(Guid.NewGuid(), organizationId, warehouseId, kind, blind);

    public StockCountLine AddLine(Guid itemId, Guid locationId, Guid? lotId, Guid? serialId, decimal systemQty)
    {
        var line = new StockCountLine(Guid.NewGuid(), Id, itemId, locationId, lotId, serialId, systemQty);
        _lines.Add(line);
        return line;
    }

    /// <summary>Physical inventory only: freeze the counted scope so the snapshot stays stable.</summary>
    public Result Freeze()
    {
        if (Kind != CountKind.Physical)
        {
            return Result.Failure(new Error("internal.count_not_physical", "Only a physical inventory can be frozen."));
        }

        if (Status != CountStatus.Open)
        {
            return Result.Failure(new Error("internal.count_not_open", "Only an open count can be frozen."));
        }

        Status = CountStatus.Frozen;
        return Result.Success();
    }

    public Result RecordCount(Guid lineId, decimal countedQty)
    {
        if (Status is not (CountStatus.Open or CountStatus.Frozen or CountStatus.Counted))
        {
            return Result.Failure(new Error("internal.count_not_countable", "This count can no longer accept entries."));
        }

        var line = _lines.FirstOrDefault(l => l.Id == lineId);
        if (line is null)
        {
            return Result.Failure(new Error("internal.count_line_not_found", "Count line not found."));
        }

        line.RecordCount(countedQty);
        Status = CountStatus.Counted;
        return Result.Success();
    }

    public Result MarkPosted()
    {
        if (Status != CountStatus.Counted)
        {
            return Result.Failure(new Error("internal.count_not_counted", "Only a counted count can be posted."));
        }

        Status = CountStatus.Posted;
        return Result.Success();
    }
}

/// <summary>A count line: system snapshot vs counted quantity; variance drives an adjustment.</summary>
public sealed class StockCountLine : Entity<Guid>
{
    private StockCountLine() : base(default!) { } // EF

    internal StockCountLine(Guid id, Guid stockCountId, Guid itemId, Guid locationId, Guid? lotId, Guid? serialId, decimal systemQty) : base(id)
    {
        StockCountId = stockCountId;
        ItemId = itemId;
        LocationId = locationId;
        LotId = lotId;
        SerialId = serialId;
        SystemQty = systemQty;
    }

    public Guid StockCountId { get; private set; }
    public Guid ItemId { get; private set; }
    public Guid LocationId { get; private set; }
    public Guid? LotId { get; private set; }
    public Guid? SerialId { get; private set; }
    public decimal SystemQty { get; private set; }
    public decimal? CountedQty { get; private set; }

    /// <summary>counted − system; null until counted. Positive means a surplus to add.</summary>
    public decimal? Variance => CountedQty is { } counted ? counted - SystemQty : null;

    public void RecordCount(decimal countedQty) => CountedQty = countedQty;
}
