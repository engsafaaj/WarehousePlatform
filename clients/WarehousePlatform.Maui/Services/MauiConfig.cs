namespace WarehousePlatform.Maui.Services;

/// <summary>
/// Runtime configuration for the MAUI prototype. Defaults point at the live pilot deployment; auth is
/// username/password against the API's pilot login (ADR-0016). Token is stored in SecureStorage.
/// </summary>
public sealed class MauiConfig
{
    public string ApiBaseUrl { get; init; } = "http://warehousepro.runasp.net";

    /// <summary>Upper bound on the offline pending-operation queue (prevents unbounded local growth).</summary>
    public int MaxQueue { get; init; } = 50;
}
