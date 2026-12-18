using System.Text.Json;
using LeanTesting.CodeAnalysis;

namespace LeanTesting.Testing;

/// <summary>
/// One conformance vector: a row of a family exported from a Lean model. Test-framework adapters
/// derive serialisable subclasses so every row becomes its own test case.
/// </summary>
public class LeanVector
{
    private JsonElement? _element;

    /// <summary>Creates a vector.</summary>
    /// <param name="family">Family name (the top-level key of the vector file).</param>
    /// <param name="index">Zero-based row index within the family.</param>
    /// <param name="json">The row as JSON text.</param>
    public LeanVector(string family, int index, string json)
    {
        Family = family;
        Index = index;
        Json = json;
    }

    /// <summary>For deserialisation by test-framework adapters.</summary>
    protected LeanVector()
    {
        Family = "";
        Json = "null";
    }

    /// <summary>Family name.</summary>
    public string Family { get; protected set; }

    /// <summary>Zero-based row index within the family.</summary>
    public int Index { get; protected set; }

    /// <summary>The row as JSON text.</summary>
    public string Json
    {
        get => _json;
        protected set
        {
            _json = value;
            _element = null;
        }
    }

    private string _json = "null";

    /// <summary>The row as a JSON element.</summary>
    public JsonElement Element => _element ??= JsonDocument.Parse(Json).RootElement.Clone();

    /// <summary>A property of the row.</summary>
    public JsonElement this[string property] => Element.GetProperty(property);

    /// <summary>An integer property.</summary>
    public long Int(string property) => this[property].GetInt64();

    /// <summary>A string property.</summary>
    public string Str(string property) => this[property].GetString()!;

    /// <summary>A boolean property.</summary>
    public bool Bool(string property) => this[property].GetBoolean();

    /// <summary>A rational property (<c>"num/den"</c> string or JSON number) as <see cref="double"/>.</summary>
    public double Rational(string property)
    {
        var value = this[property];
        return value.ValueKind == JsonValueKind.String ? LeanRational.Parse(value.GetString()!) : value.GetDouble();
    }

    /// <summary>Deserialises a property.</summary>
    public T Get<T>(string property) => this[property].Deserialize<T>()!;

    /// <inheritdoc />
    public override string ToString() => $"{Family}[{Index}]";
}

/// <summary>Reads conformance-vector files written by <c>LeanTesting.Vectors.write</c>.</summary>
public static class LeanVectors
{
    private static readonly Dictionary<string, JsonDocument> s_cache = new(StringComparer.Ordinal);

    /// <summary>The configured vector file of <see cref="LeanProject.Current"/>.</summary>
    public static string DefaultPath => LeanProject.Current.Resolve(LeanProject.Current.ConformanceVectors);

    /// <summary>Every row of <paramref name="family"/>, read from <paramref name="path"/> (or the configured file).</summary>
    public static IReadOnlyList<LeanVector> Family(string family, string? path = null)
    {
        var doc = Load(path ?? DefaultPath);
        if (!doc.RootElement.TryGetProperty(family, out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            throw new KeyNotFoundException($"Vector family '{family}' not found.");
        }

        return rows.EnumerateArray().Select((row, i) => new LeanVector(family, i, row.GetRawText())).ToList();
    }

    /// <summary>The family names in a vector file.</summary>
    public static IReadOnlyList<string> Families(string? path = null)
        => Load(path ?? DefaultPath).RootElement.EnumerateObject()
            .Where(p => p.Value.ValueKind == JsonValueKind.Array).Select(p => p.Name).ToList();

    private static JsonDocument Load(string path)
    {
        var full = Path.GetFullPath(path);
        lock (s_cache)
        {
            if (!s_cache.TryGetValue(full, out var doc))
            {
                doc = JsonDocument.Parse(File.ReadAllText(full));
                s_cache[full] = doc;
            }

            return doc;
        }
    }
}
