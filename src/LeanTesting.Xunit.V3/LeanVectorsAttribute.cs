using System.Reflection;
using LeanTesting.Testing;
using Xunit;
using Xunit.Sdk;
using Xunit.v3;

namespace LeanTesting.Xunit;

/// <summary>
/// Theory data: every row of a conformance-vector family exported from Lean. The theory takes one
/// <see cref="LeanVector"/> parameter; each row is a separate test case.
/// </summary>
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
    public override ValueTask<IReadOnlyCollection<ITheoryDataRow>> GetData(MethodInfo testMethod, DisposalTracker disposalTracker)
    {
        var path = File is null ? null : LeanProject.Current.Resolve(File);
        IReadOnlyCollection<ITheoryDataRow> rows = LeanVectors.Family(Family, path)
            .Select(v => (ITheoryDataRow)new TheoryDataRow(new SerializableLeanVector(v)))
            .ToList();
        return new ValueTask<IReadOnlyCollection<ITheoryDataRow>>(rows);
    }

    /// <inheritdoc />
    public override bool SupportsDiscoveryEnumeration() => true;
}

/// <summary>A <see cref="LeanVector"/> that xUnit v3 can serialise, so each row is its own test case.</summary>
public sealed class SerializableLeanVector : LeanVector, IXunitSerializable
{
    /// <summary>For xUnit deserialisation.</summary>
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
        Family = info.GetValue<string>(nameof(Family))!;
        Index = info.GetValue<int>(nameof(Index));
        Json = info.GetValue<string>(nameof(Json))!;
    }

    /// <inheritdoc />
    public void Serialize(IXunitSerializationInfo info)
    {
        info.AddValue(nameof(Family), Family);
        info.AddValue(nameof(Index), Index);
        info.AddValue(nameof(Json), Json);
    }
}
