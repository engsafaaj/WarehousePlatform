using Microsoft.AspNetCore.Authentication;
using WarehousePlatform.Sdk;
using WarehousePlatform.Sdk.Client;

namespace WarehousePlatform.BlazorApp.Services;

/// <summary>
/// Builds a <see cref="WarehouseApiClient"/> whose bearer token is read from the server-side auth
/// session (BFF). The access token never leaves the server — components call the API through this,
/// never with a token in the browser.
/// </summary>
public sealed class ApiClientProvider(IHttpContextAccessor accessor, IConfiguration config)
{
    private readonly string _baseUrl = config["Api:BaseUrl"] ?? "https://localhost:5080";

    public WarehouseApiClient Create() =>
        WarehouseApiClientFactory.Create(_baseUrl, async _ =>
        {
            var http = accessor.HttpContext;
            return http is null ? null : await http.GetTokenAsync("access_token");
        });
}
