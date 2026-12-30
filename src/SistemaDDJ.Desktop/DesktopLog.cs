namespace SistemaDDJ.Desktop;

public sealed class DesktopLog
{
    private readonly object _gate = new();

    public DesktopLog(string logsDirectory)
    {
        Directory.CreateDirectory(logsDirectory);
        LogFilePath = Path.Combine(logsDirectory, "desktop.log");
    }

    public string LogFilePath { get; }

    public void Info(string message) => Write("INFO", message);

    public void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception is null ? message : $"{message}{Environment.NewLine}{exception}");

    private void Write(string level, string message)
    {
        try
        {
            lock (_gate)
            {
                File.AppendAllText(
                    LogFilePath,
                    $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {level} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // El registro nunca debe impedir que la aplicación arranque o cierre.
        }
    }
}
