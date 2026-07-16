using Microsoft.AspNetCore.Http;

namespace WarehousePlatform.BuildingBlocks.Web;

/// <summary>Adds baseline security response headers. HSTS is handled separately by the host in production.</summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        headers["X-Permitted-Cross-Domain-Policies"] = "none";
        await next(context);
    }
}
