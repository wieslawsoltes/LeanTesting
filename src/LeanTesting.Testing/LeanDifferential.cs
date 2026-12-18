using System.Text.Json;

namespace LeanTesting.Testing;

/// <summary>A disagreement between the C# implementation and the Lean model.</summary>
/// <param name="Input">The input (as JSON).</param>
/// <param name="Expected">The Lean model's result (as JSON).</param>
/// <param name="Actual">The C# result (as JSON).</param>
public sealed record OracleMismatch(string Input, string Expected, string Actual)
{
    /// <inheritdoc />
    public override string ToString() => $"input {Input}: Lean {Expected}, C# {Actual}";
}

/// <summary>Differential testing of C# functions against a Lean oracle.</summary>
public static class LeanDifferential
{
    private static readonly JsonSerializerOptions s_options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>
    /// Evaluates <paramref name="implementation"/> and the oracle's <paramref name="function"/> on
    /// every input and returns the disagreements. Inputs are sent as camelCase JSON objects
    /// (anonymous types work well); results are compared as JSON values after serialisation.
    /// </summary>
    public static IReadOnlyList<OracleMismatch> Compare<TInput, TResult>(
        LeanOracle oracle,
        string function,
        IEnumerable<TInput> inputs,
        Func<TInput, TResult> implementation,
        Func<TResult, TResult, bool>? equals = null)
    {
        var mismatches = new List<OracleMismatch>();
        foreach (var input in inputs)
        {
            var args = JsonSerializer.SerializeToElement(input, s_options);
            var expected = oracle.Call(function, args);
            var actual = implementation(input);
            var same = equals is not null
                ? equals(expected.Deserialize<TResult>(s_options)!, actual)
                : JsonElementEquals(expected, JsonSerializer.SerializeToElement(actual, s_options));
            if (!same)
            {
                mismatches.Add(new OracleMismatch(args.GetRawText(), expected.GetRawText(), JsonSerializer.Serialize(actual, s_options)));
            }
        }

        return mismatches;
    }

    /// <summary>Deterministic pseudo-random integers in [<paramref name="min"/>, <paramref name="max"/>] for input generation.</summary>
    public static IEnumerable<int> Integers(int count, int min, int max, int seed = 12345)
    {
        var random = new Random(seed);
        for (var i = 0; i < count; i++)
        {
            yield return random.Next(min, max + 1);
        }
    }

    /// <summary>Structural JSON equality (numbers compared by value).</summary>
    public static bool JsonElementEquals(JsonElement a, JsonElement b)
    {
        if (a.ValueKind != b.ValueKind)
        {
            return false;
        }

        return a.ValueKind switch
        {
            JsonValueKind.Number => a.GetDecimal() == b.GetDecimal(),
            JsonValueKind.String => a.GetString() == b.GetString(),
            JsonValueKind.Array => a.GetArrayLength() == b.GetArrayLength() &&
                                   a.EnumerateArray().Zip(b.EnumerateArray()).All(p => JsonElementEquals(p.First, p.Second)),
            JsonValueKind.Object => a.EnumerateObject().Count() == b.EnumerateObject().Count() &&
                                    a.EnumerateObject().All(p => b.TryGetProperty(p.Name, out var v) && JsonElementEquals(p.Value, v)),
            _ => true,
        };
    }
}
