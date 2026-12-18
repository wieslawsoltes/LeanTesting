using Xunit.Abstractions;
using Xunit.Sdk;

namespace LeanTesting.Xunit;

/// <summary>
/// Marks a test as checking the implementation against a Lean law; adds the trait
/// <c>LeanLaw=&lt;theorem&gt;</c> so runs can be filtered (<c>--filter LeanLaw=…</c>) and reports can link
/// tests to proofs. Use <see cref="LeanAssert.LawExists"/> to also check that the theorem is audited.
/// </summary>
[TraitDiscoverer("LeanTesting.Xunit.VerifiesLawTraitDiscoverer", "LeanTesting.Xunit")]
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public sealed class VerifiesLawAttribute : Attribute, ITraitAttribute
{
    /// <summary>The trait name.</summary>
    public const string TraitName = "LeanLaw";

    /// <summary>Creates the attribute for a fully qualified theorem name.</summary>
    public VerifiesLawAttribute(string theorem) => Theorem = theorem;

    /// <summary>Fully qualified theorem name.</summary>
    public string Theorem { get; }
}

/// <summary>Trait discoverer of <see cref="VerifiesLawAttribute"/>.</summary>
public sealed class VerifiesLawTraitDiscoverer : ITraitDiscoverer
{
    /// <inheritdoc />
    public IEnumerable<KeyValuePair<string, string>> GetTraits(IAttributeInfo traitAttribute)
    {
        var theorem = traitAttribute.GetConstructorArguments().FirstOrDefault() as string ?? "";
        yield return new KeyValuePair<string, string>(VerifiesLawAttribute.TraitName, theorem);
    }
}
