using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace WarehousePlatform.BuildingBlocks.Application;

/// <summary>
/// Signs and verifies webhook payloads with HMAC-SHA256 over "{timestamp}.{body}", per ADR-0013. Receivers
/// recompute the signature and enforce a replay window. Comparison is constant-time.
/// </summary>
public static class WebhookSigner
{
    public static string Sign(string body, string secret, long unixTimestampSeconds)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{unixTimestampSeconds}.{body}"));
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>Verifies the signature and that the timestamp is within <paramref name="toleranceSeconds"/>.</summary>
    public static bool Verify(string body, string secret, long unixTimestampSeconds, string signature, long nowUnixSeconds, long toleranceSeconds = 300)
    {
        if (Math.Abs(nowUnixSeconds - unixTimestampSeconds) > toleranceSeconds)
        {
            return false; // outside the replay window
        }

        var expected = Sign(body, secret, unixTimestampSeconds);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(signature));
    }
}

/// <summary>
/// SSRF guard for outbound integration/webhook URLs: requires http(s) and rejects loopback, private, and
/// link-local hosts. DNS-rebinding-resistant resolution is a deployment concern (documented). See ADR-0013.
/// </summary>
public static class OutboundUrlGuard
{
    public static bool IsAllowed(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        var host = uri.Host;
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (IPAddress.TryParse(host, out var ip))
        {
            return !IsPrivateOrReserved(ip);
        }

        return true; // a hostname; the deployment resolver/egress policy is the final SSRF gate
    }

    private static bool IsPrivateOrReserved(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip))
        {
            return true;
        }

        var bytes = ip.GetAddressBytes();
        if (bytes.Length == 4)
        {
            return bytes[0] == 10
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 192 && bytes[1] == 168)
                || (bytes[0] == 169 && bytes[1] == 254) // link-local
                || bytes[0] == 127;
        }

        return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal;
    }
}
