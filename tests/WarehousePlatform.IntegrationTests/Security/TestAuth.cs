using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace WarehousePlatform.IntegrationTests.Security;

/// <summary>Mints JWTs for tests and exposes the validation parameters the test host trusts.</summary>
internal static class TestAuth
{
    public const string Issuer = "https://test-issuer.local";
    public const string Audience = "warehouse-api";

    public static readonly SymmetricSecurityKey SigningKey =
        new(Encoding.UTF8.GetBytes("warehouse-platform-test-signing-key-0123456789-abcdef"));

    private static readonly SymmetricSecurityKey WrongKey =
        new(Encoding.UTF8.GetBytes("some-other-key-that-should-not-validate-9876543210-zzzz"));

    public static TokenValidationParameters ValidationParameters => new()
    {
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = SigningKey,
        RequireSignedTokens = true,
        RequireExpirationTime = true,
        ClockSkew = TimeSpan.Zero,
    };

    public static string Token(
        string subject,
        Guid? organizationId = null,
        IEnumerable<string>? permissions = null,
        IEnumerable<Guid>? warehouseIds = null,
        bool platformAdmin = false,
        int expiresInMinutes = 30,
        string? audience = null,
        SymmetricSecurityKey? key = null)
    {
        var claims = new Dictionary<string, object> { ["sub"] = subject };
        if (organizationId is { } org)
        {
            claims["org_id"] = org.ToString();
        }

        if (permissions is not null)
        {
            claims["permission"] = permissions.ToArray();
        }

        if (warehouseIds is not null)
        {
            claims["warehouse_access"] = warehouseIds.Select(w => w.ToString()).ToArray();
        }

        if (platformAdmin)
        {
            claims["platform_admin"] = "true";
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = audience ?? Audience,
            IssuedAt = DateTime.UtcNow.AddMinutes(-1),
            NotBefore = DateTime.UtcNow.AddMinutes(-1),
            Expires = DateTime.UtcNow.AddMinutes(expiresInMinutes),
            Claims = claims,
            SigningCredentials = new SigningCredentials(key ?? SigningKey, SecurityAlgorithms.HmacSha256),
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    public static string ExpiredToken(string subject, Guid organizationId) =>
        Token(subject, organizationId, expiresInMinutes: -5);

    public static string WrongAudienceToken(string subject, Guid organizationId) =>
        Token(subject, organizationId, audience: "some-other-audience");

    public static string WrongSignatureToken(string subject, Guid organizationId) =>
        Token(subject, organizationId, key: WrongKey);

    /// <summary>An unsigned (alg=none) token, which the resource server must reject.</summary>
    public static string AlgNoneToken(string subject)
    {
        static string B64(string json) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var header = B64("{\"alg\":\"none\",\"typ\":\"JWT\"}");
        var payload = B64($"{{\"sub\":\"{subject}\",\"iss\":\"{Issuer}\",\"aud\":\"{Audience}\"}}");
        return $"{header}.{payload}.";
    }
}
