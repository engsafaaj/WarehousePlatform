using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web.Authorization;

namespace WarehousePlatform.BuildingBlocks.Web;

public static class WebSecurityExtensions
{
    /// <summary>Rate-limit policy for auth-sensitive / expensive endpoints.</summary>
    public const string SensitiveRateLimitPolicy = "sensitive";

    public static WebApplicationBuilder AddWarehouseSecurity(this WebApplicationBuilder builder)
    {
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddScoped<ITenantContext, TenantContext>();
        builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();

        var authority = builder.Configuration["Jwt:Authority"];
        var audience = builder.Configuration["Jwt:Audience"];
        var issuer = builder.Configuration["Jwt:Issuer"];
        var signingKey = builder.Configuration["Jwt:SigningKey"];

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false; // keep raw claim types (sub, permission, org_id...)
                options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();

                var parameters = new TokenValidationParameters
                {
                    ValidateAudience = !string.IsNullOrWhiteSpace(audience),
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,   // rejects alg=none / unsigned tokens
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };

                if (!string.IsNullOrWhiteSpace(signingKey))
                {
                    // Self-issued (symmetric HS256) mode — a pilot/standalone deployment without an
                    // external IdP (ADR-0016). Tokens are signed with this shared secret. Precedence
                    // over the authority so a configured key is unambiguous.
                    parameters.IssuerSigningKey =
                        new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(signingKey));
                    parameters.ValidateIssuer = !string.IsNullOrWhiteSpace(issuer);
                    parameters.ValidIssuer = issuer;
                }
                else
                {
                    // External OIDC (asymmetric / JWKS) mode — the API is a resource server (ADR-0003).
                    if (!string.IsNullOrWhiteSpace(authority))
                    {
                        options.Authority = authority;
                    }
                    parameters.ValidateIssuer = !string.IsNullOrWhiteSpace(authority);
                    parameters.ValidIssuer = authority;
                }

                options.TokenValidationParameters = parameters;
            });

        // Every endpoint requires an authenticated user unless it opts out with AllowAnonymous.
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Partition per principal (fall back to connection) so one caller cannot exhaust others.
            options.AddPolicy(SensitiveRateLimitPolicy, httpContext =>
            {
                var partitionKey = httpContext.User.FindFirst("sub")?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "anonymous";
                return System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 5,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    });
            });
            options.OnRejected = async (context, cancellationToken) =>
            {
                var http = context.HttpContext;
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                http.Response.Headers.RetryAfter = "60";
                var problems = http.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many requests.",
                        Extensions = { ["code"] = "rate_limit_exceeded" },
                    },
                });
            };
        });

        return builder;
    }

    public static WebApplication UseWarehouseSecurity(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<SecurityHeadersMiddleware>();

        // Emit Problem Details for otherwise body-less error status codes (401/403/404...).
        app.UseStatusCodePages(async statusContext =>
        {
            var http = statusContext.HttpContext;
            if (http.Response.HasStarted)
            {
                return;
            }

            var problems = http.RequestServices.GetRequiredService<IProblemDetailsService>();
            await problems.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = http,
                ProblemDetails = { Status = http.Response.StatusCode },
            });
        });

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        return app;
    }

    /// <summary>Requires a specific permission on an endpoint (function-level authorization).</summary>
    public static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, string permission)
        => builder.RequireAuthorization(PermissionPolicyProvider.Prefix + permission);

    /// <summary>Same as <see cref="RequirePermission(RouteHandlerBuilder,string)"/> for grouped routes.</summary>
    public static RouteGroupBuilder RequirePermission(this RouteGroupBuilder builder, string permission)
        => builder.RequireAuthorization(PermissionPolicyProvider.Prefix + permission);
}
