namespace WarehousePlatform.ArchitectureTests;

/// <summary>
/// PHASE-12 deployment guards. The inventory ledger is append-only and that must hold on EVERY
/// deployment provider, not only PostgreSQL. This asserts the SQL Server migration set carries the
/// equivalent immutability trigger (ADR-0008/0015) — a missing trigger would silently weaken the
/// core inventory guarantee on the SQL Server deploy target.
/// </summary>
public class DeploymentTests
{
    [Fact]
    public void SqlServer_migration_set_enforces_ledger_immutability()
    {
        var dir = Path.Combine(RepoRoot(), "src", "Persistence",
            "WarehousePlatform.Persistence.SqlServer", "Migrations");
        Assert.True(Directory.Exists(dir), $"SQL Server migrations folder not found at {dir}");

        var all = string.Concat(Directory.EnumerateFiles(dir, "*.cs").Select(File.ReadAllText));

        Assert.Contains("trg_inventory_transactions_immutable", all);
        Assert.Contains("CREATE TRIGGER", all);
        Assert.Contains("inventory_transactions is append-only", all);
    }

    [Fact]
    public void SqlServer_migration_set_covers_the_ledger_table()
    {
        var dir = Path.Combine(RepoRoot(), "src", "Persistence",
            "WarehousePlatform.Persistence.SqlServer", "Migrations");
        var all = string.Concat(Directory.EnumerateFiles(dir, "*.cs").Select(File.ReadAllText));

        // The generated schema must include the ledger table (proves the SQL Server set is real).
        Assert.Contains("inventory_transactions", all);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not locate the repo root (AGENTS.md).");
    }
}
