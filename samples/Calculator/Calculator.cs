namespace Calculator;

/// <summary>Arithmetic helpers modelled in lean/LeanTestingExample/Clamp.lean.</summary>
public static class Calc
{
    /// <summary>Clamps <paramref name="x"/> to [<paramref name="lo"/>, <paramref name="hi"/>].</summary>
    [LeanTesting.LeanLaw(LeanTesting.LeanLaws.LeanTestingExample.Clamp.clamp_within)]
    public static int Clamp(int lo, int hi, int x)
    {
        if (x < lo)
        {
            return lo;
        }

        if (x > hi)
        {
            return hi;
        }

        return x;
    }
}
