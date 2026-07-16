namespace WarehousePlatform.BuildingBlocks.Domain;

/// <summary>
/// Marks an aggregate whose inserts/updates/deletes are recorded in the immutable audit log.
/// The persistence interceptor picks these up automatically on SaveChanges.
/// </summary>
public interface IAuditable;
