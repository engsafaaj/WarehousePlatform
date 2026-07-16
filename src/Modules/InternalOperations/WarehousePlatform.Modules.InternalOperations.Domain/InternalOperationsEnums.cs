namespace WarehousePlatform.Modules.InternalOperations.Domain;

public enum RelocationStatus
{
    Posted = 1,
    Reversed = 2,
}

/// <summary>Multi-step transfer lifecycle: request → approve → ship (in transit) → receive (closed).</summary>
public enum TransferStatus
{
    Requested = 1,
    Approved = 2,
    InTransit = 3,
    Received = 4,
    Cancelled = 5,
}

/// <summary>Approval lifecycle shared by adjustments and scrap orders.</summary>
public enum ApprovalStatus
{
    Draft = 1,
    Approved = 2,
    Posted = 3,
    Reversed = 4,
}

/// <summary>Distinguishes a partial recurring cycle count from a full physical inventory / stocktake.</summary>
public enum CountKind
{
    Cycle = 1,
    Physical = 2,
}

public enum CountStatus
{
    Open = 1,
    Frozen = 2,
    Counted = 3,
    Posted = 4,
}

public enum ReplenishmentStatus
{
    Pending = 1,
    Completed = 2,
    Cancelled = 3,
}
