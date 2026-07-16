namespace WarehousePlatform.Modules.Inbound.Domain;

public enum ExpectedReceiptStatus
{
    Open = 1,
    Closed = 2,
}

public enum GoodsReceiptStatus
{
    Draft = 1,
    Posted = 2,
    Reversed = 3,
}

public enum PutawayStatus
{
    Pending = 1,
    Completed = 2,
    Cancelled = 3,
}
