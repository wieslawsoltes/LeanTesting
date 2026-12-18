using LeanTesting.CodeAnalysis;

namespace LeanTesting.Testing;

/// <summary>Project-level checks returning their violations (empty when they hold).</summary>
public static class LeanChecks
{
    /// <summary>Files whose committed inventory entry no longer matches the source.</summary>
    public static IReadOnlyList<string> StaleInventory(LeanTestingConfig? config = null)
    {
        config ??= LeanProject.Current;
        return CoverageGate.StaleFiles(config, MethodInventory.Read(config.Resolve(config.Inventory)));
    }

    /// <summary>Violations of the coverage gate (freshness, ratchet, complete families).</summary>
    public static IReadOnlyList<string> CoverageGateViolations(LeanTestingConfig? config = null)
        => CoverageGate.Check(config ?? LeanProject.Current).Errors;

    /// <summary>Proof coverage of the current sources.</summary>
    public static CoverageSummary Coverage(LeanTestingConfig? config = null)
    {
        config ??= LeanProject.Current;
        return MethodCoverage.Summarise(MethodCoverage.Compute(MethodInventory.Build(config), LawManifest.Load(config), config.Coverage));
    }

    /// <summary>Source-contract violations.</summary>
    public static IReadOnlyList<string> ContractViolations(LeanTestingConfig? config = null)
        => ContractChecker.Check(config ?? LeanProject.Current);

    /// <summary>Whether <paramref name="theorem"/> is a registered, audited law.</summary>
    public static bool LawExists(string theorem, LeanTestingConfig? config = null)
        => LawManifest.Load(config ?? LeanProject.Current).Any(l => l.Theorem == theorem);
}
