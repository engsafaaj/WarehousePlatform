namespace WarehousePlatform.Modules.Returns.Domain;

public enum ReturnType
{
    Customer = 1,
    Internal = 2,
    Supplier = 3,
}

public enum ReturnStatus
{
    Draft = 1,
    Received = 2,
    Dispositioned = 3,
    Reversed = 4,
    Cancelled = 5,
}

/// <summary>What happens to returned stock after inspection.</summary>
public enum DispositionType
{
    Restock = 1,          // release to Available
    Quarantine = 2,       // keep quarantined
    Scrap = 3,            // issue out
    ReturnToSupplier = 4, // issue out (back to supplier)
    Rework = 5,           // route to a rework order
}

public enum RmaStatus
{
    Open = 1,
    Closed = 2,
}
