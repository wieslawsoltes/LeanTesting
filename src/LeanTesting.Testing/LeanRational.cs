using System.Globalization;

namespace LeanTesting.Testing;

/// <summary>Exact rationals as exported by <c>LeanTesting.Vectors.rat</c> (<c>"num/den"</c>, or a plain integer).</summary>
public static class LeanRational
{
    /// <summary>Parses a rational into numerator and denominator.</summary>
    public static (System.Numerics.BigInteger Numerator, System.Numerics.BigInteger Denominator) ParseExact(string text)
    {
        var slash = text.IndexOf('/');
        var num = System.Numerics.BigInteger.Parse(slash < 0 ? text.Trim() : text.Substring(0, slash).Trim(), CultureInfo.InvariantCulture);
        var den = slash < 0 ? System.Numerics.BigInteger.One : System.Numerics.BigInteger.Parse(text.Substring(slash + 1).Trim(), CultureInfo.InvariantCulture);
        if (den.IsZero)
        {
            throw new FormatException($"Zero denominator in '{text}'.");
        }

        return (num, den);
    }

    /// <summary>Parses a rational to the nearest <see cref="double"/>.</summary>
    public static double Parse(string text)
    {
        var (n, d) = ParseExact(text);
        return (double)n / (double)d;
    }

    /// <summary>Parses a rational to <see cref="decimal"/> (exact when representable).</summary>
    public static decimal ParseDecimal(string text)
    {
        var (n, d) = ParseExact(text);
        return (decimal)n / (decimal)d;
    }
}
