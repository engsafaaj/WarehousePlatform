using WarehousePlatform.Sdk;
using WarehousePlatform.Sdk.Client;

namespace WarehousePlatform.Maui.Services;

/// <summary>Builds a <see cref="WarehouseApiClient"/> whose token comes from SecureStorage.</summary>
public sealed class MauiApiClientProvider(MauiConfig config, SecureTokenStore tokens)
{
    public string BaseUrl => config.ApiBaseUrl;

    public WarehouseApiClient Create() =>
        WarehouseApiClientFactory.Create(config.ApiBaseUrl, _ => tokens.LoadAsync());
}
