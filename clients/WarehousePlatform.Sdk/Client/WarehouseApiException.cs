namespace WarehousePlatform.Sdk.Client;

/// <summary>
/// Thrown for a non-success API response. Carries the parsed RFC 9457 <see cref="Problem"/>
/// (when the server returned problem+json) so clients can surface the server's message verbatim.
/// </summary>
public sealed class WarehouseApiException(int statusCode, ProblemDetail? problem, string? rawBody)
    : Exception(problem?.ToDisplayString() ?? $"API request failed with HTTP {statusCode}.")
{
    /// <summary>HTTP status code of the failed response.</summary>
    public int StatusCode { get; } = statusCode;

    /// <summary>Parsed Problem Details, or null if the body was not problem+json.</summary>
    public ProblemDetail? Problem { get; } = problem;

    /// <summary>The raw response body (for logging/diagnostics; never contains a token).</summary>
    public string? RawBody { get; } = rawBody;

    /// <summary>True for 401/403 — the client should trigger re-auth / hide the action.</summary>
    public bool IsAuthFailure => StatusCode is 401 or 403;
}
