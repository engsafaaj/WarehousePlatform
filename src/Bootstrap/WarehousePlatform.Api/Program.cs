using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Api;
using WarehousePlatform.Api.Endpoints;
using WarehousePlatform.Api.HealthChecks;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.BuildingBlocks.Infrastructure;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Persistence;
using WarehousePlatform.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["correlationId"] = context.HttpContext.Items[CorrelationIdMiddleware.ItemKey];
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    });
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddSingleton<IClock, UtcClock>();

// Persistence — provider selected by config (Postgres primary/dev; SQL Server deploy target). ADR-0002/0015.
builder.Services.AddWarehouseDatabase(builder.Configuration);
builder.Services.AddScoped<WarehousePlatform.Persistence.Inventory.MovementEngine>();
builder.Services.AddScoped<WarehousePlatform.Persistence.Inventory.InventoryReconciliation>();
builder.Services.AddScoped<WarehousePlatform.Persistence.Inbound.InboundService>();
builder.Services.AddScoped<WarehousePlatform.Persistence.InternalOperations.InternalOperationsService>();
builder.Services.AddScoped<WarehousePlatform.Persistence.Outbound.OutboundService>();
builder.Services.AddScoped<WarehousePlatform.Persistence.Returns.ReturnsService>();
builder.Services.AddScoped<WarehousePlatform.Persistence.Quality.QualityService>();
builder.Services.AddScoped<WarehousePlatform.Persistence.Replenishment.ReplenishmentService>();
builder.Services.AddScoped<WarehousePlatform.Persistence.Reporting.ReportingService>();
builder.Services.AddScoped<WarehousePlatform.Persistence.Integrations.IntegrationsService>();

// Authentication, authorization, tenant context, security middleware, rate limiting.
builder.AddWarehouseSecurity();

builder.Services.AddHealthChecks()
    .AddCheck<DbReadyHealthCheck>("database", tags: ["ready"]);

var app = builder.Build();

// Controlled migration deploy step (AGENTS.md §9, ADR-0015): `WarehousePlatform.Api migrate` applies
// the configured provider's migration set + seeds the permission catalog, then exits with 0/1.
// Production NEVER auto-migrates on a normal startup — this gated command is the only path.
if (args.Contains("migrate", StringComparer.OrdinalIgnoreCase))
{
    return await MigrationRunner.RunAsync(app.Services, app.Logger);
}

app.UseExceptionHandler();
app.UseWarehouseSecurity();

app.MapOpenApi().AllowAnonymous(); // serves /openapi/v1.json (OpenAPI 3.1)

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();

app.MapGet("/api/v1/ping", (IClock clock) => Results.Ok(new PingResponse("ok", clock.UtcNow))).AllowAnonymous();

app.MapAuthEndpoints(app.Configuration);
app.MapMeEndpoints();
app.MapOrganizationEndpoints();
app.MapIdentityEndpoints();
app.MapCatalogEndpoints();
app.MapWarehouseTopologyEndpoints();
app.MapImportExportEndpoints();
app.MapInventoryEndpoints();
app.MapInboundEndpoints();
app.MapInternalOperationsEndpoints();
app.MapOutboundEndpoints();
app.MapReturnsEndpoints();
app.MapQualityEndpoints();
app.MapReplenishmentReportingEndpoints();
app.MapIntegrationsEndpoints();

// Dev convenience only: best-effort migrate + seed when a database is actually reachable.
// Production applies migrations and seeds as controlled deploy steps (see AGENTS.md / DevOps docs).
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
    try
    {
        if (await db.Database.CanConnectAsync())
        {
            await db.Database.MigrateAsync();
            await DatabaseSeeder.SeedPermissionCatalogAsync(db);
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Startup migrate/seed skipped (database unavailable).");
    }
}

app.Run();
return 0;

internal sealed record PingResponse(string Status, DateTimeOffset Utc);

/// <summary>Exposed so the integration tests can host the app via WebApplicationFactory.</summary>
public partial class Program;
