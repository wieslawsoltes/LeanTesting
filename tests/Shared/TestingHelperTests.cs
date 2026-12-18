using System.Text.Json;
using LeanTesting.Testing;
using Xunit;

namespace LeanTesting.Xunit.Tests;

public class TestingHelperTests
{
    [Theory]
    [InlineData("3/4", 0.75)]
    [InlineData("-1/8", -0.125)]
    [InlineData("5", 5.0)]
    [InlineData(" 7 / 2 ", 3.5)]
    public void Rational_Parses(string text, double expected) => Assert.Equal(expected, LeanRational.Parse(text));

    [Fact]
    public void Rational_KeepsExactValues()
    {
        Assert.Equal(0.1m, LeanRational.ParseDecimal("1/10"));
        Assert.Equal((new System.Numerics.BigInteger(-3), new System.Numerics.BigInteger(9)), LeanRational.ParseExact("-3/9"));
        Assert.Throws<FormatException>(() => LeanRational.Parse("1/0"));
    }

    [Fact]
    public void Vector_ReadsTypedProperties()
    {
        var v = new LeanVector("f", 2, """{ "n": 3, "s": "a", "q": "1/4", "d": 0.5, "b": true, "xs": [1, 2] }""");
        Assert.Equal(3, v.Int("n"));
        Assert.Equal("a", v.Str("s"));
        Assert.Equal(0.25, v.Rational("q"));
        Assert.Equal(0.5, v.Rational("d"));
        Assert.True(v.Bool("b"));
        Assert.Equal(new[] { 1, 2 }, v.Get<int[]>("xs"));
        Assert.Equal("f[2]", v.ToString());
    }

    [Fact]
    public void Vectors_ListFamiliesAndRejectUnknownOnes()
    {
        Assert.Contains("clamp", LeanVectors.Families());
        Assert.Equal(4, LeanVectors.Family("clamp").Count);
        Assert.Throws<KeyNotFoundException>(() => LeanVectors.Family("missing"));
    }

    [Theory]
    [InlineData("1", "1.0", true)]
    [InlineData("[1, {\"a\": \"x\"}]", "[1, {\"a\": \"x\"}]", true)]
    [InlineData("{\"a\": 1, \"b\": 2}", "{\"b\": 2, \"a\": 1}", true)]
    [InlineData("{\"a\": 1}", "{\"a\": 1, \"b\": 2}", false)]
    [InlineData("[1]", "[1, 2]", false)]
    [InlineData("true", "false", false)]
    [InlineData("\"a\"", "1", false)]
    public void JsonEquality_IsStructural(string a, string b, bool expected)
        => Assert.Equal(expected, LeanDifferential.JsonElementEquals(JsonDocument.Parse(a).RootElement, JsonDocument.Parse(b).RootElement));

    [Fact]
    public void Integers_AreDeterministicAndInRange()
    {
        var a = LeanDifferential.Integers(50, -3, 3, seed: 1).ToList();
        Assert.Equal(a, LeanDifferential.Integers(50, -3, 3, seed: 1));
        Assert.All(a, x => Assert.InRange(x, -3, 3));
    }

    [Fact]
    public void Close_UsesRelativeTolerance()
    {
        LeanAssert.Close(1e6, 1e6 + 1e-4, 1e-9);
        Assert.ThrowsAny<Exception>(() => LeanAssert.Close(1.0, 1.1, 1e-3, "x"));
    }
}
