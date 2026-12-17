using System.Diagnostics;

namespace HospitalityOS.Api.Tests;

/// <summary>What a one-shot API process did: its exit code and everything it wrote.</summary>
public sealed record ProcessResult(int ExitCode, string Output);

/// <summary>
/// Runs the API's build output in this test's folder like a container does (<c>dotnet HospitalityOS.Api.dll &lt;verb&gt;</c>),
/// with only the environment the test gives: inherited connection strings, environment names, signing keys and
/// telemetry settings are removed first.
/// </summary>
public static class ApiProcess
{
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(4);

    public static async Task<ProcessResult> RunAsync(string verb, IReadOnlyDictionary<string, string> environment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "HospitalityOS.Api.dll"));
        start.ArgumentList.Add(verb);

        foreach (var key in start.Environment.Keys.Where(key => key.StartsWith("ConnectionStrings__", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("ASPNETCORE_", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("DOTNET_ENVIRONMENT", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("Auth__", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("Demo", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("OTEL_", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            start.Environment.Remove(key);
        }

        foreach (var (key, value) in environment)
        {
            start.Environment[key] = value;
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"The {verb} process did not start.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        return new ProcessResult(process.ExitCode, await stdout + Environment.NewLine + await stderr);
    }
}
