using LeanTesting.CodeAnalysis;

namespace LeanTesting.Testing;

/// <summary>Locates the LeanTesting project (its <c>leantesting.json</c>) from a test run.</summary>
public static class LeanProject
{
    private static readonly object s_gate = new();
    private static LeanTestingConfig? s_current;

    /// <summary>
    /// The configuration found above <see cref="AppContext.BaseDirectory"/> (the test output
    /// directory), or above the current directory. Throws when there is none.
    /// </summary>
    public static LeanTestingConfig Current
    {
        get
        {
            lock (s_gate)
            {
                return s_current ??= LeanTestingConfig.Find(AppContext.BaseDirectory)
                    ?? LeanTestingConfig.Find(Directory.GetCurrentDirectory())
                    ?? throw new FileNotFoundException(
                        $"{LeanTestingConfig.FileName} was not found above {AppContext.BaseDirectory} or {Directory.GetCurrentDirectory()}.");
            }
        }
    }

    /// <summary>Uses <paramref name="config"/> instead of searching (for tests of the tooling itself).</summary>
    public static void Use(LeanTestingConfig config)
    {
        lock (s_gate)
        {
            s_current = config;
        }
    }
}
