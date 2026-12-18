namespace LeanTesting.Testing;

/// <summary>
/// Shared oracle for a test class (for example an xUnit class fixture). Derive and set
/// <see cref="ExecutableName"/>; the built executable is used when present, otherwise
/// <c>lake exe</c> when <see cref="AllowLake"/> is set, otherwise <see cref="Oracle"/> is <c>null</c>
/// and tests can skip.
/// </summary>
public abstract class LeanOracleFixture : IDisposable
{
    private readonly Lazy<LeanOracle?> _oracle;

    /// <summary>Creates the fixture; the process starts on first use.</summary>
    protected LeanOracleFixture() => _oracle = new Lazy<LeanOracle?>(StartOracle);

    /// <summary>The Lake executable target that serves the oracle.</summary>
    protected abstract string ExecutableName { get; }

    /// <summary>Whether to fall back to <c>lake exe</c> (builds on demand; needs elan on PATH).</summary>
    protected virtual bool AllowLake => false;

    /// <summary>The running oracle, or <c>null</c> when it is unavailable.</summary>
    public LeanOracle? Oracle => _oracle.Value;

    /// <summary>Why the oracle is unavailable (for skip messages).</summary>
    public string UnavailableReason => $"Lean oracle '{ExecutableName}' is not built (run `lake build {ExecutableName}`).";

    private LeanOracle? StartOracle()
    {
        var built = LeanOracle.FindBuiltExecutable(ExecutableName);
        if (built is not null)
        {
            return LeanOracle.Start(built, LeanProject.Current.Resolve(LeanProject.Current.LeanDirectory));
        }

        return AllowLake ? LeanOracle.StartLake(LeanProject.Current.Resolve(LeanProject.Current.LeanDirectory), ExecutableName) : null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_oracle.IsValueCreated)
        {
            _oracle.Value?.Dispose();
        }

        GC.SuppressFinalize(this);
    }
}
