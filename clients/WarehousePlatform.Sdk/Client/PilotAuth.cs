using System.Net.Http.Json;

namespace WarehousePlatform.Sdk.Client;

/// <summary>Result of a successful pilot login: the bearer token and its lifetime (seconds).</summary>
public sealed record PilotLoginResult(string AccessToken, int ExpiresIn);

/// <summary>
/// Username/password login against the API's self-issued pilot endpoint (<c>POST /api/v1/auth/token</c>,
/// ADR-0016). Used by all client prototypes to obtain a bearer token for the live pilot deployment
/// (which has no external IdP). The token is then stored per platform (BFF cookie / DPAPI / SecureStorage).
/// </summary>
public static class PilotAuth
{
    public static async Task<PilotLoginResult?> LoginAsync(
        string baseUrl, string username, string password, CancellationToken ct = default)
    {
        using var http = new HttpClient();
        using var resp = await http.PostAsJsonAsync(
            $"{baseUrl.TrimEnd('/')}/api/v1/auth/token",
            new { username, password }, ct).ConfigureAwait(false);

        if (!resp.IsSuccessStatusCode)
        {
            return null;
        }

        var dto = await resp.Content.ReadFromJsonAsync<TokenDto>(ct).ConfigureAwait(false);
        return dto is null ? null : new PilotLoginResult(dto.AccessToken, dto.ExpiresIn);
    }

    private sealed record TokenDto(string AccessToken, string TokenType, int ExpiresIn);
}
