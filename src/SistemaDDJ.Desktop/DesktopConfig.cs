using System.Security.Cryptography;
using System.Text.Json;

namespace SistemaDDJ.Desktop;

public sealed class DesktopConfig
{
    public int PostgresPort { get; set; } = 55432;
    public string PostgresPassword { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = "web_ddj";

    public static DesktopConfig LoadOrCreate(string path, DesktopLog log)
    {
        DesktopConfig config;
        if (File.Exists(path))
        {
            var json = File.ReadAllText(path);
            config = JsonSerializer.Deserialize<DesktopConfig>(json)
                ?? throw new InvalidOperationException($"La configuración local está vacía o es inválida: {path}");
        }
        else
        {
            config = new DesktopConfig
            {
                PostgresPort = NetworkPorts.FindFree(55432),
                PostgresPassword = RandomNumberGenerator.GetHexString(32)
            };
        }

        var changed = false;
        if (string.IsNullOrWhiteSpace(config.PostgresPassword))
        {
            config.PostgresPassword = RandomNumberGenerator.GetHexString(32);
            changed = true;
        }

        if (config.PostgresPort is < 1024 or > 65535)
        {
            config.PostgresPort = NetworkPorts.FindFree(55432);
            changed = true;
        }

        if (string.IsNullOrWhiteSpace(config.DatabaseName))
        {
            config.DatabaseName = "web_ddj";
            changed = true;
        }

        if (changed || !File.Exists(path))
        {
            config.Save(path);
            log.Info($"Configuración local creada en {path} (puerto PostgreSQL {config.PostgresPort}).");
        }

        return config;
    }

    public void Save(string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
}
