using System.Net.Http.Headers;

namespace WarehousePlatform.Sdk.Client;

/// <summary>
/// Turns any non-success API response into a <see cref="WarehouseApiException"/> carrying the
/// parsed RFC 9457 body, so the Kiota-generated calls throw a rich, displayable error instead of
/// a bare status code. Success responses pass through untouched (no body buffering).
/// </summary>
public sealed class ProblemDetailsHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.IsSuccessStatusCode || response.Content is null)
            return response;

        var mediaType = response.Content.Headers.ContentType?.MediaType;
        var isProblem = mediaType is "application/problem+json" or "application/json";
        var body = isProblem
            ? await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)
            : null;

        throw new WarehouseApiException(
            (int)response.StatusCode,
            body is null ? null : ProblemDetail.TryParse(body),
            body);
    }
}
