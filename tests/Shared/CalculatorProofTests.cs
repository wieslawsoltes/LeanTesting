using Calculator;
using LeanTesting.Testing;
using LeanTesting.Xunit;
using Xunit;

namespace LeanTesting.Xunit.Tests;

/// <summary>The sample's tests, written the way a consuming project would write them.</summary>
public class CalculatorProofTests : IClassFixture<ClampOracle>
{
    private readonly ClampOracle _fixture;

    public CalculatorProofTests(ClampOracle fixture) => _fixture = fixture;

    [Theory]
    [LeanVectors("clamp")]
    [VerifiesLaw("LeanTestingExample.Clamp.clamp_within")]
    public void Clamp_ReplaysLeanVectors(LeanVector v)
        => Assert.Equal(v.Int("result"), Calc.Clamp((int)v.Int("lo"), (int)v.Int("hi"), (int)v.Int("x")));

    [Fact]
    [VerifiesLaw("LeanTestingExample.Clamp.clamp_within")]
    [VerifiesLaw("LeanTestingExample.Clamp.clamp_idempotent")]
    public void LinkedLawsAreAudited()
    {
        LeanAssert.LawExists("LeanTestingExample.Clamp.clamp_within");
        LeanAssert.LawExists("LeanTestingExample.Clamp.clamp_idempotent");
        Assert.False(LeanChecks.LawExists("LeanTestingExample.Clamp.nope"));
    }

    [Fact]
    public void ProjectIsFullyProvedAndFresh()
    {
        LeanAssert.InventoryIsFresh();
        LeanAssert.CoverageGatePasses();
        LeanAssert.ContractsHold();
        LeanAssert.ProofCoverageAtLeast(100);
    }

    [Fact]
    public void Clamp_AgreesWithTheLeanOracleOnRandomInputs()
    {
        var oracle = _fixture.Oracle;
        if (oracle is null)
        {
            OracleUnavailable(_fixture.UnavailableReason);
            return;
        }

        Assert.Contains("clamp", oracle.Functions());
        var inputs = LeanDifferential.Integers(300, -1000, 1000, seed: 7)
            .Zip(LeanDifferential.Integers(300, -1000, 1000, seed: 8), LeanDifferential.Integers(300, -1500, 1500, seed: 9))
            .Select(t => new { Lo = Math.Min(t.First, t.Second), Hi = Math.Max(t.First, t.Second), X = t.Third });
        LeanAssert.AgreesWithOracle(oracle, "clamp", inputs, i => Calc.Clamp(i.Lo, i.Hi, i.X));
        LeanAssert.MatchesOracle(oracle, "clamp", new { lo = 0, hi = 10, x = 12 }, Calc.Clamp(0, 10, 12));
    }

    [Fact]
    public void Oracle_ReportsErrorsAsExceptions()
    {
        var oracle = _fixture.Oracle;
        if (oracle is null)
        {
            OracleUnavailable(_fixture.UnavailableReason);
            return;
        }

        Assert.Contains("unknown function", Assert.Throws<LeanOracleException>(() => oracle.Call("nope")).Message);
        Assert.Throws<LeanOracleException>(() => oracle.Call("clamp", new { lo = 0 }));
    }

    [Fact]
    public void Differential_ReportsDisagreements()
    {
        var oracle = _fixture.Oracle;
        if (oracle is null)
        {
            OracleUnavailable(_fixture.UnavailableReason);
            return;
        }

        var mismatches = LeanDifferential.Compare(oracle, "clamp", new[] { new { Lo = 0, Hi = 10, X = 12 } }, i => i.X);
        Assert.Equal("input {\"lo\":0,\"hi\":10,\"x\":12}: Lean 10, C# 12", Assert.Single(mismatches).ToString());
    }

    internal static void OracleUnavailable(string reason)
    {
        // CI sets LEANTESTING_REQUIRE_ORACLE=1 after building the Lean project, so a missing oracle fails there.
        Assert.True(Environment.GetEnvironmentVariable("LEANTESTING_REQUIRE_ORACLE") != "1", reason);
#if XUNIT_V3
        Assert.Skip(reason);
#endif
    }
}

/// <summary>The example oracle, shared by the tests of a class.</summary>
public sealed class ClampOracle : LeanOracleFixture
{
    protected override string ExecutableName => "leantesting_example_oracle";
}
