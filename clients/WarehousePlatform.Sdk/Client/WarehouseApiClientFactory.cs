using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace WarehousePlatform.Sdk.Client;

/// <summary>
/// Builds a configured <see cref="WarehouseApiClient"/>: bearer auth from the caller's token
/// source (scoped to the API host), the default Kiota middleware, and the Problem Details handler
/// so failures throw <see cref="WarehouseApiException"/>. This is the single wiring point every
/// prototype (WPF/MAUI/Blazor) shares.
/// </summary>
public static class WarehouseApiClientFactory
{
    /// <summary>Create a client that reads its bearer token from <paramref name="tokenSource"/>.</summary>
    public static WarehouseApiClient Create(string baseUrl, Func<CancellationToken, Task<string?>> tokenSource)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
        var host = new Uri(baseUrl).Host;
        var authProvider = new BaseBearerTokenAuthenticationProvider(
            new DelegatingAccessTokenProvider(tokenSource, host));

        var pipeline = new ProblemDetailsHandler
        {
            InnerHandler = KiotaClientFactory.GetDefaultHttpMessageHandler()
        };
        var httpClient = new HttpClient(pipeline);

        var adapter = new HttpClientRequestAdapter(authProvider, httpClient: httpClient)
        {
            BaseUrl = baseUrl.TrimEnd('/')
        };
        return new WarehouseApiClient(adapter);
    }

    /// <summary>Create an anonymous client (health/ping only) — no token attached.</summary>
    public static WarehouseApiClient CreateAnonymous(string baseUrl)
        => Create(baseUrl, _ => Task.FromResult<string?>(null));
}
