using System.Text.Json;

namespace WarehousePlatform.Maui.Services;

/// <summary>A queued receive operation. The idempotency key is minted once, when queued, and reused
/// on every submit attempt — so a reconnect flush can never double-submit (the server dedupes).</summary>
public sealed record PendingReceive(
    Guid WarehouseId, Guid ItemId, Guid? LocationId, decimal Quantity, string IdempotencyKey);

/// <summary>
/// A bounded, persisted offline queue (ADR-0014 / PHASE-11). Bounded so local storage can't grow
/// unbounded; persisted to app data so a restart keeps pending work; idempotency-keyed so a flush
/// after reconnect submits each op exactly once.
/// </summary>
public sealed class PendingQueue(MauiConfig config)
{
    private static readonly JsonSerializerOptions Opts = new(JsonSerializerDefaults.Web);
    private readonly string _path = Path.Combine(FileSystem.AppDataDirectory, "pending.json");
    private readonly Lock _gate = new();

    public IReadOnlyList<PendingReceive> Items => Load();

    public int Count => Load().Count;

    /// <summary>Enqueue an op; returns false if the bound is reached (caller surfaces "queue full").</summary>
    public bool TryEnqueue(PendingReceive op)
    {
        lock (_gate)
        {
            var list = Load();
            if (list.Count >= config.MaxQueue) return false;
            list.Add(op);
            Save(list);
            return true;
        }
    }

    public void Remove(string idempotencyKey)
    {
        lock (_gate)
        {
            var list = Load();
            list.RemoveAll(x => x.IdempotencyKey == idempotencyKey);
            Save(list);
        }
    }

    private List<PendingReceive> Load()
    {
        if (!File.Exists(_path)) return [];
        try { return JsonSerializer.Deserialize<List<PendingReceive>>(File.ReadAllText(_path), Opts) ?? []; }
        catch (JsonException) { return []; }
    }

    private void Save(List<PendingReceive> list) =>
        File.WriteAllText(_path, JsonSerializer.Serialize(list, Opts));
}
