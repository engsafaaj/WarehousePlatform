using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Api.HealthChecks;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.BuildingBlocks.Infrastructure;
using WarehousePlatform.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddSingleton<IClock, UtcClock>();

// Provider-neutral usage; PostgreSQL is the primary provider (ADR-0002).
var connectionString = builder.Configuration.GetConnectionString("warehouse")
    ?? "Host=localhost;Database=warehouse;Username=postgres";
builder.Services.AddDbContext<PlatformDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddHealthChecks()
    .AddCheck<DbReadyHealthCheck>("database", tags: ["ready"]);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// Correlation id: honour an inbound X-Correlation-ID or mint one; echo it and scope logs by it.
app.Use(async (context, next) =>
{
    const string header = "X-Correlation-ID";
    var correlationId = context.Request.Headers.TryGetValue(header, out var incoming)
        && !string.IsNullOrWhiteSpace(incoming)
        ? incoming.ToString()
        : Guid.NewGuid().ToString("N");

    context.Response.Headers[header] = correlationId;
    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Request");
    using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
    {
        await next(context);
    }
});

app.MapOpenApi(); // serves /openapi/v1.json (OpenAPI 3.1)

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

var v1 = app.MapGroup("/api/v1");
v1.MapGet("/ping", (IClock clock) => Results.Ok(new PingResponse("ok", clock.UtcNow)));

app.Run();

internal sealed record PingResponse(string Status, DateTimeOffset Utc);

/// <summary>Exposed so the integration tests can host the app via WebApplicationFactory.</summary>
public partial class Program;
