namespace WarehousePlatform.Maui.Services;

/// <summary>
/// Stores the access token in platform <see cref="SecureStorage"/> (Keychain / Keystore /
/// DataProtection) — never plaintext, never in a shared preference (AGENTS.md §8, ADR-0014).
/// </summary>
public sealed class SecureTokenStore
{
    private const string Key = "wp.access_token";

    public Task SaveAsync(string token) => SecureStorage.Default.SetAsync(Key, token);

    public Task<string?> LoadAsync() => SecureStorage.Default.GetAsync(Key);

    public void Clear() => SecureStorage.Default.Remove(Key);
}
