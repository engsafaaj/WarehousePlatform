namespace WarehousePlatform.Modules.Quality.Domain;

public enum QualityOrderStatus
{
    Open = 1,
    Sampled = 2,
    Inspected = 3,
    Accepted = 4,
    Rejected = 5,
}

public enum ReworkStatus
{
    Open = 1,
    Completed = 2,
    Cancelled = 3,
}
