using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using WarehousePlatform.BuildingBlocks.Infrastructure;

namespace WarehousePlatform.Api.HealthChecks;

/// <summary>Readiness probe: can we actually reach the database? Kept cheap (a connectivity check).</summary>
public sealed class DbReadyHealthCheck(PlatformDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        return canConnect
            ? HealthCheckResult.Healthy("Database reachable.")
            : HealthCheckResult.Unhealthy("Database not reachable.");
    }
}
