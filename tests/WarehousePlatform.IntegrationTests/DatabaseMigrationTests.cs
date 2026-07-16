using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using WarehousePlatform.BuildingBlocks.Infrastructure;

namespace WarehousePlatform.IntegrationTests;

/// <summary>
/// Proves the baseline migration applies to an EMPTY PostgreSQL database and the schema is usable.
/// Requires Docker; when it is unavailable the test is skipped (not silently passed).
/// </summary>
public sealed class DatabaseMigrationTests : IAsyncLifetime
{
    private PostgreSqlContainer? _postgres;
    private string? _skipReason;

    public async ValueTask InitializeAsync()
    {
        try
        {
            _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
            await _postgres.StartAsync();
        }
        catch (Exception ex)
        {
            _skipReason = ex.Message;
            _postgres = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }
    }

    [Fact]
    public async Task Migration_applies_from_empty_database_and_table_is_queryable()
    {
        if (_postgres is null)
        {
            Assert.Skip($"Docker/Testcontainers unavailable: {_skipReason}");
        }
        else
        {
            var options = new DbContextOptionsBuilder<PlatformDbContext>()
                .UseNpgsql(_postgres.GetConnectionString())
                .Options;

            await using var db = new PlatformDbContext(options);
            await db.Database.MigrateAsync();

            Assert.True(await db.Database.CanConnectAsync());
            Assert.Equal(0, await db.PlatformMeta.CountAsync());
        }
    }
}
