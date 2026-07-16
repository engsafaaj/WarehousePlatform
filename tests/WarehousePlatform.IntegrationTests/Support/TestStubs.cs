using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.IntegrationTests.Support;

/// <summary>Unscoped context stubs for constructing a <see cref="WarehouseDbContext"/> outside a request.</summary>
internal static class TestStubs
{
    public static WarehouseDbContext NewContext(DbContextOptions<WarehouseDbContext> options) =>
        new(options, new UnscopedTenant(), new SystemUser(), new SystemClock());

    public sealed class UnscopedTenant : ITenantContext
    {
        public Guid? OrganizationId => null;
        public bool HasTenant => false;
        public bool IsUnscoped => true;
    }

    public sealed class SystemUser : ICurrentUser
    {
        public bool IsAuthenticated => false;
        public string? Subject => "system";
        public string? Issuer => "test";
        public Guid? OrganizationId => null;
        public bool IsPlatformAdmin => true;
        public IReadOnlySet<string> Permissions => new HashSet<string>();
        public IReadOnlySet<Guid> AccessibleWarehouseIds => new HashSet<Guid>();
        public string? CorrelationId => null;
        public bool HasPermission(string permission) => false;
        public bool CanAccessWarehouse(Guid warehouseId) => false;
    }

    public sealed class SystemClock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }
}
