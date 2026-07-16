using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace WarehousePlatform.Wpf.Services;

/// <summary>
/// Stores the access token encrypted with Windows DPAPI (per-user scope) — never in plaintext
/// (AGENTS.md §8). The ciphertext lives under %LOCALAPPDATA%; only the signed-in Windows user can
/// decrypt it. This is the WPF token store required by ADR-0014.
/// </summary>
public sealed class DpapiTokenStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("WarehousePlatform.Wpf.v1");

    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WarehousePlatform", "token.bin");

    public void Save(string token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var cipher = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(token), Entropy, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(_path, cipher);
    }

    public string? Load()
    {
        if (!File.Exists(_path)) return null;
        try
        {
            var plain = ProtectedData.Unprotect(
                File.ReadAllBytes(_path), Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch (CryptographicException) { return null; } // tampered / different user → treat as no token
    }

    public void Clear()
    {
        if (File.Exists(_path)) File.Delete(_path);
    }
}
