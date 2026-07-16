using Microsoft.Kiota.Abstractions.Authentication;

namespace WarehousePlatform.Sdk.Client;

/// <summary>
/// Supplies the bearer token from a caller-provided callback, so each client fetches it from its
/// own secure store (WPF → DPAPI, MAUI → SecureStorage, Blazor → server-side session). The SDK
/// never stores or persists a token itself. Tokens are only attached to the allowed API host.
/// </summary>
public sealed class DelegatingAccessTokenProvider(
    Func<CancellationToken, Task<string?>> tokenSource,
    params string[] allowedHosts) : IAccessTokenProvider
{
    public AllowedHostsValidator AllowedHostsValidator { get; } = new(allowedHosts);

    public async Task<string> GetAuthorizationTokenAsync(
        Uri uri,
        Dictionary<string, object>? additionalAuthenticationContext = null,
        CancellationToken cancellationToken = default)
    {
        if (!AllowedHostsValidator.IsUrlHostValid(uri))
            return string.Empty; // never attach the token to a non-API host
        var token = await tokenSource(cancellationToken).ConfigureAwait(false);
        return token ?? string.Empty;
    }
}
