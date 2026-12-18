using System.Reflection;
using LeanTesting.Testing;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace LeanTesting.Xunit;

/// <summary>
/// Theory data: every row of a conformance-vector family exported from Lean. The theory takes one
/// <see cref="LeanVector"/> parameter; each row is a separate test case.
/// </summary>
/// <example>
/// <code>
/// [Theory, LeanVectors("clamp")]
/// public void Clamp_matches_model(LeanVector v)
///     => Assert.Equal(v.Int("result"), Calc.Clamp((int)v.Int("lo"), (int)v.Int("hi"), (int)v.Int("x")));
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class LeanVectorsAttribute : DataAttribute
{
    /// <summary>Creates the attribute for <paramref name="family"/>.</summary>
    public LeanVectorsAttribute(string family) => Family = family;

    /// <summary>The vector family.</summary>
    public string Family { get; }

    /// <summary>Vector file (project-relative); defaults to the configured <c>conformanceVectors</c>.</summary>
    public string? File { get; set; }

    /// <inheritdoc />
    public override IEnumerable<object[]> GetData(MethodInfo testMethod)
    {
        var path = File is null ? null : LeanProject.Current.Resolve(File);
        return LeanVectors.Family(Family, path).Select(v => new object[] { new SerializableLeanVector(v) });
    }
}

/// <summary>A <see cref="LeanVector"/> that xUnit v2 can serialise, so each row is its own test case.</summary>
public sealed class SerializableLeanVector : LeanVector, IXunitSerializable
{
    /// <summary>For xUnit deserialisation.</summary>
    [Obsolete("Called by the xUnit serializer.", error: false)]
    public SerializableLeanVector()
    {
    }

    /// <summary>Wraps <paramref name="vector"/>.</summary>
    public SerializableLeanVector(LeanVector vector) : base(vector.Family, vector.Index, vector.Json)
    {
    }

    /// <inheritdoc />
    public void Deserialize(IXunitSerializationInfo info)
    {
        Family = info.GetValue<string>(nameof(Family));
        Index = info.GetValue<int>(nameof(Index));
        Json = info.GetValue<string>(nameof(Json));
    }

    /// <inheritdoc />
    public void Serialize(IXunitSerializationInfo info)
    {
        info.AddValue(nameof(Family), Family);
        info.AddValue(nameof(Index), Index);
        info.AddValue(nameof(Json), Json);
    }
}
