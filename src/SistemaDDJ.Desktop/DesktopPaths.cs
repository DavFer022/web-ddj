namespace SistemaDDJ.Desktop;

// Separa los datos persistentes del cliente de la carpeta de programa:
// el instalador reemplaza el programa y nunca toca DataRoot.
public sealed class DesktopPaths(string dataRoot)
{
    public string DataRoot { get; } = Path.GetFullPath(dataRoot);
    public string PgData => Path.Combine(DataRoot, "pgdata");
    public string Images => Path.Combine(DataRoot, "images");
    public string ConfigDirectory => Path.Combine(DataRoot, "config");
    public string Backups => Path.Combine(DataRoot, "backups");
    public string Logs => Path.Combine(DataRoot, "logs");
    public string WebView2 => Path.Combine(DataRoot, "webview2");
    public string ConfigFile => Path.Combine(ConfigDirectory, "desktop.json");

    public static DesktopPaths Resolve(string[] args)
    {
        var dataDir = GetArgument(args, "--data-dir");
        if (string.IsNullOrWhiteSpace(dataDir))
            dataDir = Environment.GetEnvironmentVariable("DDJ_DATA_DIR");
        if (string.IsNullOrWhiteSpace(dataDir))
        {
            dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SistemaDDJ",
                "data");
        }

        return new DesktopPaths(dataDir);
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(DataRoot);
        Directory.CreateDirectory(Images);
        Directory.CreateDirectory(ConfigDirectory);
        Directory.CreateDirectory(Backups);
        Directory.CreateDirectory(Logs);
        Directory.CreateDirectory(WebView2);
    }

    private static string? GetArgument(string[] args, string name)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return i + 1 < args.Length ? args[i + 1] : null;
            var prefix = name + "=";
            if (args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return args[i][prefix.Length..];
        }

        return null;
    }
}
