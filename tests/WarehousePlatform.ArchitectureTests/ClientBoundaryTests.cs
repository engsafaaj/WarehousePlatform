using System.Text.RegularExpressions;

namespace WarehousePlatform.ArchitectureTests;

/// <summary>
/// PHASE-11 boundary: the client prototypes under <c>clients/</c> are thin OpenAPI consumers. They
/// may reference ONLY the generated SDK — never a server Domain / Persistence / BuildingBlocks /
/// Bootstrap project. This keeps inventory business logic out of the clients (AGENTS.md §1,
/// ADR-0014). Scans the .csproj files as text so it needs no device-TFM assembly loading.
/// </summary>
public partial class ClientBoundaryTests
{
    private static readonly string[] ForbiddenReferenceMarkers =
    [
        @"\src\", "/src/", "Modules", "Persistence", "BuildingBlocks", "Bootstrap",
    ];

    [Fact]
    public void Client_projects_reference_only_the_generated_sdk()
    {
        var clientsDir = Path.Combine(RepoRoot(), "clients");
        Assert.True(Directory.Exists(clientsDir), $"clients directory not found at {clientsDir}");

        var violations = new List<string>();
        foreach (var csproj in Directory.EnumerateFiles(clientsDir, "*.csproj", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(csproj);
            foreach (Match m in ProjectReferenceRegex().Matches(text))
            {
                var include = m.Groups["p"].Value;
                if (include.Contains("WarehousePlatform.Sdk", StringComparison.OrdinalIgnoreCase))
                {
                    continue; // the one allowed reference
                }
                if (ForbiddenReferenceMarkers.Any(marker => include.Contains(marker, StringComparison.OrdinalIgnoreCase)))
                {
                    violations.Add($"{Path.GetFileName(csproj)} -> {include}");
                }
            }
        }

        Assert.True(violations.Count == 0,
            "Client prototypes must reference only WarehousePlatform.Sdk. Offending references: "
            + string.Join("; ", violations));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !(File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) &&
                 Directory.Exists(Path.Combine(dir.FullName, "clients"))))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not locate the repo root (AGENTS.md + clients/).");
    }

    [GeneratedRegex("""<ProjectReference\s+Include="(?<p>[^"]+)""")]
    private static partial Regex ProjectReferenceRegex();
}
