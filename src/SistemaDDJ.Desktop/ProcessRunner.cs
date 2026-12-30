using System.Diagnostics;

namespace SistemaDDJ.Desktop;

public sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);

public static class ProcessRunner
{
    // captureOutput=false evita redirigir stdout/stderr cuando el proceso lanza
    // un hijo de larga vida (pg_ctl start): el hijo heredaría el pipe y la
    // lectura nunca terminaría aunque el proceso padre ya haya salido.
    public static ProcessResult Run(
        string fileName,
        IReadOnlyList<string> arguments,
        string? workingDirectory = null,
        IReadOnlyDictionary<string, string>? environment = null,
        int timeoutMilliseconds = 120_000,
        bool captureOutput = true)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = captureOutput,
            RedirectStandardError = captureOutput,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory ?? Path.GetDirectoryName(fileName) ?? Environment.CurrentDirectory
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);
        if (environment is not null)
        {
            foreach (var (key, value) in environment)
                startInfo.Environment[key] = value;
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"No se pudo iniciar '{fileName}'.");
        var stdout = captureOutput ? process.StandardOutput.ReadToEndAsync() : null;
        var stderr = captureOutput ? process.StandardError.ReadToEndAsync() : null;

        if (!process.WaitForExit(timeoutMilliseconds))
        {
            try { process.Kill(entireProcessTree: true); } catch { /* best effort */ }
            throw new TimeoutException($"'{Path.GetFileName(fileName)}' no terminó dentro de {timeoutMilliseconds / 1000} s.");
        }

        process.WaitForExit();
        return new ProcessResult(
            process.ExitCode,
            stdout?.GetAwaiter().GetResult() ?? string.Empty,
            stderr?.GetAwaiter().GetResult() ?? string.Empty);
    }
}
