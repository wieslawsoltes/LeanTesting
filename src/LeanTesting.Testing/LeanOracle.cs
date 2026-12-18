using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LeanTesting.Testing;

/// <summary>Raised when the oracle answers with an error or stops responding.</summary>
public sealed class LeanOracleException : Exception
{
    /// <summary>Creates the exception.</summary>
    public LeanOracleException(string message) : base(message)
    {
    }
}

/// <summary>
/// Client of a Lean oracle executable (<c>LeanTesting.Oracle.serve</c>): a long-lived process that
/// evaluates executable Lean models on JSON arguments, used for differential testing of C# code
/// against the proved model. Calls are serialised; dispose to stop the process.
/// </summary>
public sealed class LeanOracle : IDisposable
{
    private readonly Process _process;
    private readonly object _gate = new();
    private long _nextId;

    private LeanOracle(Process process) => _process = process;

    /// <summary>Starts an oracle executable directly.</summary>
    public static LeanOracle Start(string executable, string? workingDirectory = null, params string[] arguments)
    {
        var info = new ProcessStartInfo(executable)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = workingDirectory ?? Directory.GetCurrentDirectory(),
        };
        foreach (var a in arguments)
        {
            info.ArgumentList.Add(a);
        }

        var process = Process.Start(info) ?? throw new LeanOracleException($"Could not start {executable}.");
        process.ErrorDataReceived += (_, _) => { };
        process.BeginErrorReadLine();
        return new LeanOracle(process);
    }

    /// <summary>Starts <c>lake exe <paramref name="exe"/></c> in the Lean project directory.</summary>
    public static LeanOracle StartLake(string leanDirectory, string exe, string lake = "lake")
        => Start(lake, leanDirectory, "exe", exe);

    /// <summary>
    /// Finds the Lake build output <c>.lake/build/bin/<paramref name="exe"/></c> of the configured Lean project;
    /// returns <c>null</c> when it has not been built (tests can then skip).
    /// </summary>
    public static string? FindBuiltExecutable(string exe, string? leanDirectory = null)
    {
        var dir = leanDirectory ?? LeanProject.Current.Resolve(LeanProject.Current.LeanDirectory);
        foreach (var name in new[] { exe, exe + ".exe" })
        {
            var path = Path.Combine(dir, ".lake", "build", "bin", name);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>Calls <paramref name="function"/> with <paramref name="args"/>; returns the result JSON.</summary>
    public JsonElement Call(string function, object? args = null)
    {
        lock (_gate)
        {
            var id = ++_nextId;
            var request = new JsonObject
            {
                ["id"] = id,
                ["fn"] = function,
                ["args"] = args is null ? null : JsonSerializer.SerializeToNode(args),
            };
            _process.StandardInput.WriteLine(request.ToJsonString());
            _process.StandardInput.Flush();
            var line = _process.StandardOutput.ReadLine()
                ?? throw new LeanOracleException($"The oracle exited while evaluating {function}.");
            using var reply = JsonDocument.Parse(line);
            var root = reply.RootElement;
            if (!root.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
            {
                var error = root.TryGetProperty("error", out var e) ? e.GetString() : line;
                throw new LeanOracleException($"{function}: {error}");
            }

            return root.GetProperty("result").Clone();
        }
    }

    /// <summary>Calls <paramref name="function"/> and deserialises the result.</summary>
    public T Call<T>(string function, object? args = null) => Call(function, args).Deserialize<T>()!;

    /// <summary>The functions the oracle serves.</summary>
    public IReadOnlyList<string> Functions() => Call<List<string>>("__list");

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.StandardInput.Close();
                if (!_process.WaitForExit(5000))
                {
                    _process.Kill();
                }
            }
        }
        catch (InvalidOperationException)
        {
            // Already gone.
        }

        _process.Dispose();
    }
}
