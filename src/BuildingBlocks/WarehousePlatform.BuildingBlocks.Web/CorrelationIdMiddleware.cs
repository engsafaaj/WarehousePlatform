using Microsoft.AspNetCore.Http;

namespace WarehousePlatform.BuildingBlocks.Web;

/// <summary>
/// Honours an inbound <c>X-Correlation-ID</c> or mints one, stores it for the request, and echoes it
/// on the response. Downstream (audit, logs, Problem Details) reads it from <see cref="HttpContext.Items"/>.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    public const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.TryGetValue(HeaderName, out var incoming)
            && !string.IsNullOrWhiteSpace(incoming)
            ? incoming.ToString()
            : Guid.NewGuid().ToString("N");

        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        await next(context);
    }
}
