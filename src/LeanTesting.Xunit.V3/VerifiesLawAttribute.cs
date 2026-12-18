using Xunit.v3;

namespace LeanTesting.Xunit;

/// <summary>
/// Marks a test as checking the implementation against a Lean law; adds the trait
/// <c>LeanLaw=&lt;theorem&gt;</c> so runs can be filtered and reports can link tests to proofs.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class VerifiesLawAttribute : Attribute, ITraitAttribute
{
    /// <summary>The trait name.</summary>
    public const string TraitName = "LeanLaw";

    /// <summary>Creates the attribute for a fully qualified theorem name.</summary>
    public VerifiesLawAttribute(string theorem) => Theorem = theorem;

    /// <summary>Fully qualified theorem name.</summary>
    public string Theorem { get; }

    /// <inheritdoc />
    public IReadOnlyCollection<KeyValuePair<string, string>> GetTraits()
        => new[] { new KeyValuePair<string, string>(TraitName, Theorem) };
}
