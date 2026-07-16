namespace WarehousePlatform.Modules.Outbound.Domain;

public enum IssueOrderType
{
    InternalConsumption = 1,
    Project = 2,
    Department = 3,
    TransferShipment = 4,
}

public enum IssueOrderStatus
{
    Draft = 1,
    Allocated = 2,
    Picked = 3,
    Packed = 4,
    Staged = 5,
    Dispatched = 6,
    Reversed = 7,
    Cancelled = 8,
}

/// <summary>Stock removal strategy at allocation/pick — distinct from cost valuation (ADR-0011).</summary>
public enum RemovalStrategy
{
    Fifo = 1,
    Fefo = 2,
}

public enum AllocationStatus
{
    Allocated = 1,
    Picked = 2,
    ShortPicked = 3,
    Cancelled = 4,
}

public enum BackorderStatus
{
    Open = 1,
    Released = 2,
    Cancelled = 3,
}

public enum PackageStatus
{
    Open = 1,
    Packed = 2,
}

public enum DispatchStatus
{
    Draft = 1,
    Dispatched = 2,
    Reversed = 3,
}
