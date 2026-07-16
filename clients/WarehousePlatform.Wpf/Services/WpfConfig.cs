namespace WarehousePlatform.Wpf.Services;

/// <summary>
/// Runtime configuration for the WPF prototype. Defaults point at the live pilot deployment; auth is
/// username/password against the API's pilot login (ADR-0016). Token is stored with Windows DPAPI.
/// </summary>
public sealed class WpfConfig
{
    public string ApiBaseUrl { get; init; } = "http://warehousepro.runasp.net";
}
