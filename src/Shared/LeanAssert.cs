using System.Globalization;
using LeanTesting.Testing;
using Xunit;

namespace LeanTesting.Xunit;

/// <summary>Assertions that tie a test suite to its Lean proofs.</summary>
public static class LeanAssert
{
    /// <summary>Fails unless at least <paramref name="percent"/>% of non-trivial methods are covered by Lean laws.</summary>
    public static void ProofCoverageAtLeast(int percent)
    {
        var s = LeanChecks.Coverage();
        Assert.True(s.Percent >= percent, $"Lean proof coverage is {s.Covered}/{s.Methods} ({s.Percent}%), below {percent}%.");
    }

    /// <summary>Fails when the coverage gate (freshness, ratchet, complete files) reports violations.</summary>
    public static void CoverageGatePasses() => NoViolations("coverage gate", LeanChecks.CoverageGateViolations());

    /// <summary>Fails when a source contract no longer matches the code or its law.</summary>
    public static void ContractsHold() => NoViolations("source contracts", LeanChecks.ContractViolations());

    /// <summary>Fails when the committed method inventory is stale.</summary>
    public static void InventoryIsFresh() => NoViolations("method inventory", LeanChecks.StaleInventory());

    /// <summary>Fails unless <paramref name="theorem"/> is a registered, audited law.</summary>
    public static void LawExists(string theorem)
        => Assert.True(LeanChecks.LawExists(theorem), $"{theorem} is not in the laws manifest.");

    /// <summary>Relative/absolute closeness, the comparison used for rational vectors replayed in floating point.</summary>
    public static void Close(double expected, double actual, double tolerance = 1e-9, string? label = null)
        => Assert.True(
            Math.Abs(expected - actual) <= tolerance * Math.Max(1.0, Math.Abs(expected)),
            $"{label ?? "value"}: expected {expected.ToString("R", CultureInfo.InvariantCulture)}, actual {actual.ToString("R", CultureInfo.InvariantCulture)}");

    /// <summary>Fails unless the C# result equals the Lean oracle's result for <paramref name="args"/>.</summary>
    public static void MatchesOracle<T>(LeanOracle oracle, string function, object args, T actual)
        => Assert.Equal(oracle.Call<T>(function, args), actual);

    /// <summary>
    /// Differential test: fails when <paramref name="implementation"/> disagrees with the Lean
    /// oracle's <paramref name="function"/> on any input, listing up to 20 disagreements.
    /// </summary>
    public static void AgreesWithOracle<TInput, TResult>(
        LeanOracle oracle, string function, IEnumerable<TInput> inputs, Func<TInput, TResult> implementation)
    {
        var mismatches = LeanDifferential.Compare(oracle, function, inputs, implementation);
        Assert.True(mismatches.Count == 0,
            $"{mismatches.Count} disagreement(s) with the Lean model '{function}':\n  " + string.Join("\n  ", mismatches.Take(20)));
    }

    private static void NoViolations(string what, IReadOnlyList<string> violations)
        => Assert.True(violations.Count == 0, $"{what}: {violations.Count} violation(s)\n  " + string.Join("\n  ", violations.Take(50)));
}
