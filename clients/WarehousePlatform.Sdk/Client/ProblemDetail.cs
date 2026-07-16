using System.Text.Json;
using System.Text.Json.Serialization;

namespace WarehousePlatform.Sdk.Client;

/// <summary>
/// RFC 9457 Problem Details as returned by the WarehousePlatform API (with its stable
/// machine-readable <c>errorCode</c>, <c>traceId</c> and <c>correlationId</c> extensions).
/// The API is the single source of truth for validation; clients display these verbatim and
/// never re-implement the rule that produced them.
/// </summary>
public sealed record ProblemDetail
{
    [JsonPropertyName("type")] public string? Type { get; init; }
    [JsonPropertyName("title")] public string? Title { get; init; }
    [JsonPropertyName("status")] public int? Status { get; init; }
    [JsonPropertyName("detail")] public string? Detail { get; init; }
    [JsonPropertyName("instance")] public string? Instance { get; init; }
    [JsonPropertyName("errorCode")] public string? ErrorCode { get; init; }
    [JsonPropertyName("traceId")] public string? TraceId { get; init; }
    [JsonPropertyName("correlationId")] public string? CorrelationId { get; init; }

    /// <summary>Per-field validation messages (RFC 9457 <c>errors</c> extension), if any.</summary>
    [JsonPropertyName("errors")] public Dictionary<string, string[]>? Errors { get; init; }

    private static readonly JsonSerializerOptions Opts = new(JsonSerializerDefaults.Web);

    /// <summary>Parse a problem+json body; returns null if it is not valid Problem Details.</summary>
    public static ProblemDetail? TryParse(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try { return JsonSerializer.Deserialize<ProblemDetail>(body, Opts); }
        catch (JsonException) { return null; }
    }

    /// <summary>A single human-readable line for prototypes (title + detail + field errors).</summary>
    public string ToDisplayString()
    {
        var head = Title ?? Type ?? $"HTTP {Status}";
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(Detail)) parts.Add(Detail!);
        if (Errors is { Count: > 0 })
            parts.AddRange(Errors.SelectMany(kv => kv.Value.Select(v => $"{kv.Key}: {v}")));
        return parts.Count == 0 ? head : $"{head} — {string.Join("; ", parts)}";
    }
}
