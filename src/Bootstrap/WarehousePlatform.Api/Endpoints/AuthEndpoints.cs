using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;

namespace WarehousePlatform.Api.Endpoints;

/// <summary>
/// Self-issued pilot login (ADR-0016). Exposes <c>POST /api/v1/auth/token</c> ONLY when a symmetric
/// <c>Jwt:SigningKey</c> is configured (the pilot/standalone mode without an external IdP). Validates
/// a single configured pilot credential (constant-time) and issues an HS256 JWT with the pilot org +
/// full permissions. In an OIDC deployment (Jwt:Authority set, no SigningKey) this endpoint is absent
/// and tokens come from the external IdP instead.
/// </summary>
internal static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app, IConfiguration config)
    {
        var signingKey = config["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(signingKey))
        {
            return; // OIDC mode — no self-issued login.
        }

        app.MapPost("/api/v1/auth/token", (LoginRequest request, IConfiguration cfg) =>
        {
            var key = cfg["Jwt:SigningKey"];
            var user = cfg["Auth:Pilot:Username"];
            var pass = cfg["Auth:Pilot:Password"];
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
            {
                return Results.NotFound();
            }

            if (!ConstantTimeEquals(request.Username, user) || !ConstantTimeEquals(request.Password, pass))
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized,
                    title: "Invalid credentials.", type: "https://httpstatuses.io/401");
            }

            var claims = new Dictionary<string, object>
            {
                ["sub"] = user,
                [WarehouseClaims.PlatformAdmin] = "true",
                [WarehouseClaims.Permission] = Permissions.All.ToArray(),
            };
            var orgId = cfg["Auth:Pilot:OrganizationId"];
            if (!string.IsNullOrWhiteSpace(orgId))
            {
                claims[WarehouseClaims.OrganizationId] = orgId;
            }

            const int lifetimeHours = 8;
            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = cfg["Jwt:Issuer"],
                Audience = cfg["Jwt:Audience"],
                IssuedAt = DateTime.UtcNow.AddMinutes(-1),
                NotBefore = DateTime.UtcNow.AddMinutes(-1),
                Expires = DateTime.UtcNow.AddHours(lifetimeHours),
                Claims = claims,
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256),
            };
            var token = new JsonWebTokenHandler().CreateToken(descriptor);
            return Results.Ok(new TokenResponse(token, "Bearer", lifetimeHours * 3600));
        })
        .AllowAnonymous()
        .RequireRateLimiting(WebSecurityExtensions.SensitiveRateLimitPolicy);
    }

    private static bool ConstantTimeEquals(string? provided, string expected)
    {
        var a = SHA256.HashData(Encoding.UTF8.GetBytes(provided ?? string.Empty));
        var b = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        return CryptographicOperations.FixedTimeEquals(a, b);
    }
}

internal sealed record LoginRequest(string? Username, string? Password);
internal sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresIn);
