using System.Reflection;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Audit.Domain;
using WarehousePlatform.Modules.IdentityAccess.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Organizations.Domain;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.ArchitectureTests;

/// <summary>
/// Enforces the pinned architecture rules by reflection: Domain layers stay free of infrastructure
/// frameworks, and no generic repository abstraction leaks in.
/// </summary>
public class LayeringTests
{
    private static readonly string[] ForbiddenInDomain =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Npgsql",
    ];

    public static TheoryData<Assembly> DomainAssemblies =>
    [
        typeof(Entity<>).Assembly,                 // BuildingBlocks.Domain
        typeof(InventoryDomainAssembly).Assembly,  // Inventory.Domain
        typeof(User).Assembly,                     // IdentityAccess.Domain
        typeof(Organization).Assembly,             // Organizations.Domain
        typeof(AuditLogEntry).Assembly,            // Audit.Domain
    ];

    [Theory]
    [MemberData(nameof(DomainAssemblies))]
    public void Domain_assemblies_do_not_reference_infrastructure_frameworks(Assembly domainAssembly)
    {
        var offenders = domainAssembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(name => ForbiddenInDomain.Any(f => name.StartsWith(f, StringComparison.Ordinal)))
            .ToList();

        Assert.True(offenders.Count == 0,
            $"{domainAssembly.GetName().Name} must not reference: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void No_generic_repository_abstraction_exists()
    {
        Assembly[] production =
        [
            typeof(Entity<>).Assembly,
            typeof(WarehouseDbContext).Assembly,
            typeof(Program).Assembly,
            typeof(User).Assembly,
            typeof(Organization).Assembly,
            typeof(AuditLogEntry).Assembly,
        ];

        var offenders = production
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsGenericTypeDefinition && t.Name.StartsWith("IRepository", StringComparison.Ordinal))
            .Select(t => t.FullName!)
            .ToList();

        Assert.True(offenders.Count == 0,
            $"No generic repository abstraction allowed. Found: {string.Join(", ", offenders)}");
    }
}
