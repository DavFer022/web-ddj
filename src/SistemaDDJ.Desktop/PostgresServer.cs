using Npgsql;

namespace SistemaDDJ.Desktop;

// Administra una instancia PostgreSQL privada del cliente con los binarios
// portables incluidos en la instalación. Los datos viven en DataRoot/pgdata.
public sealed class PostgresServer
{
    private readonly DesktopPaths _paths;
    private readonly DesktopConfig _config;
    private readonly DesktopLog _log;
    private readonly string _binDirectory;
    private bool _startedByUs;

    public PostgresServer(DesktopPaths paths, DesktopConfig config, DesktopLog log, string? binDirectory = null)
    {
        _paths = paths;
        _config = config;
        _log = log;
        _binDirectory = ResolveBinDirectory(binDirectory);
    }

    public string ConnectionString => new NpgsqlConnectionStringBuilder
    {
        Host = "127.0.0.1",
        Port = _config.PostgresPort,
        Database = _config.DatabaseName,
        Username = "postgres",
        Password = _config.PostgresPassword,
        Pooling = true
    }.ConnectionString;

    public static string ResolveBinDirectory(string? explicitPath = null)
    {
        var configured = explicitPath ?? Environment.GetEnvironmentVariable("DDJ_PGSQL_BIN");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var full = Path.GetFullPath(configured);
            if (!Directory.Exists(full))
                throw new InvalidOperationException($"La carpeta DDJ_PGSQL_BIN no existe: {full}");
            return full;
        }

        var bundled = Path.Combine(AppContext.BaseDirectory, "pgsql", "bin");
        if (Directory.Exists(bundled)) return bundled;

        throw new InvalidOperationException(
            "No se encontraron los binarios de PostgreSQL. Usa el instalador o define DDJ_PGSQL_BIN.");
    }

    public void Start()
    {
        EnsureInitialized();
        if (IsRunning())
        {
            _log.Info("PostgreSQL ya estaba en ejecución; se reutiliza la instancia.");
            _startedByUs = true;
            return;
        }

        if (!NetworkPorts.IsFree(_config.PostgresPort))
        {
            _config.PostgresPort = NetworkPorts.FindFree(_config.PostgresPort + 1);
            _config.Save(_paths.ConfigFile);
            _log.Info($"El puerto anterior estaba ocupado; PostgreSQL usará {_config.PostgresPort}.");
        }

        var logFile = Path.Combine(_paths.Logs, "postgres.log");
        var serverOptions = $"-p {_config.PostgresPort} -c listen_addresses=127.0.0.1";
        _log.Info($"Iniciando PostgreSQL en 127.0.0.1:{_config.PostgresPort}...");
        var result = RunPg(
            "pg_ctl.exe",
            ["-D", _paths.PgData, "-l", logFile, "-o", serverOptions, "start", "-w", "-t", "60"],
            timeoutMilliseconds: 90_000,
            captureOutput: false);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"No se pudo iniciar PostgreSQL (código {result.ExitCode}). " +
                $"{result.StandardError} {ReadLogTail(logFile)}");
        }

        _startedByUs = true;
        _log.Info("PostgreSQL iniciado.");
    }

    public bool IsRunning() =>
        RunPg("pg_ctl.exe", ["-D", _paths.PgData, "status"], timeoutMilliseconds: 15_000, captureOutput: false).ExitCode == 0;

    public async Task<bool> EnsureDatabaseAsync(CancellationToken cancellationToken = default)
    {
        var admin = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres" };
        await using var connection = new NpgsqlConnection(admin.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var check = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @nombre", connection))
        {
            check.Parameters.AddWithValue("nombre", _config.DatabaseName);
            if (await check.ExecuteScalarAsync(cancellationToken) is not null) return false;
        }

        var escaped = _config.DatabaseName.Replace("\"", "\"\"");
        await using var create = new NpgsqlCommand($"CREATE DATABASE \"{escaped}\"", connection);
        await create.ExecuteNonQueryAsync(cancellationToken);
        _log.Info($"Base de datos '{_config.DatabaseName}' creada.");
        return true;
    }

    public Task BackupBeforeMigrationAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            var pgDump = Path.Combine(_binDirectory, "pg_dump.exe");
            if (!File.Exists(pgDump))
                throw new InvalidOperationException($"No se encontró pg_dump en {_binDirectory}.");

            Directory.CreateDirectory(_paths.Backups);
            var file = Path.Combine(_paths.Backups, $"pre-migration-{DateTime.Now:yyyyMMdd-HHmmss}.dump");
            var result = ProcessRunner.Run(
                pgDump,
                ["-h", "127.0.0.1", "-p", _config.PostgresPort.ToString(), "-U", "postgres",
                 "-d", _config.DatabaseName, "-Fc", "-f", file],
                environment: new Dictionary<string, string> { ["PGPASSWORD"] = _config.PostgresPassword },
                timeoutMilliseconds: 300_000);
            if (result.ExitCode != 0 || !File.Exists(file))
                throw new InvalidOperationException($"Falló el respaldo previo a la migración: {result.StandardError}");

            _log.Info($"Respaldo previo a migración: {file}");
            var oldBackups = Directory.GetFiles(_paths.Backups, "pre-migration-*.dump")
                .OrderByDescending(path => path, StringComparer.OrdinalIgnoreCase)
                .Skip(5);
            foreach (var old in oldBackups)
            {
                try { File.Delete(old); } catch { /* retención best effort */ }
            }
        }, cancellationToken);

    public void Stop()
    {
        if (!_startedByUs) return;
        _startedByUs = false;
        try
        {
            NpgsqlConnection.ClearAllPools();
            if (!IsRunning()) return;
            var result = RunPg(
                "pg_ctl.exe",
                ["-D", _paths.PgData, "-m", "fast", "stop", "-w", "-t", "30"],
                timeoutMilliseconds: 45_000,
                captureOutput: false);
            _log.Info($"PostgreSQL detenido (código {result.ExitCode}).");
        }
        catch (Exception ex)
        {
            _log.Error("No se pudo detener PostgreSQL.", ex);
        }
    }

    private void EnsureInitialized()
    {
        if (File.Exists(Path.Combine(_paths.PgData, "PG_VERSION"))) return;

        _log.Info("Inicializando el clúster PostgreSQL local...");
        var passwordFile = Path.Combine(_paths.ConfigDirectory, $"initdb-{Guid.NewGuid():N}.pw");
        File.WriteAllText(passwordFile, _config.PostgresPassword + Environment.NewLine);
        try
        {
            var result = RunPg(
                "initdb.exe",
                ["-D", _paths.PgData, "-U", "postgres", $"--pwfile={passwordFile}",
                 "-E", "UTF8", "--locale=C", "--auth=scram-sha-256"],
                timeoutMilliseconds: 180_000);
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"Falló la inicialización de PostgreSQL (código {result.ExitCode}). {result.StandardError}");
            }

            _log.Info("Clúster PostgreSQL inicializado.");
        }
        finally
        {
            try { File.Delete(passwordFile); } catch { /* archivo temporal */ }
        }
    }

    private ProcessResult RunPg(
        string executable,
        IReadOnlyList<string> arguments,
        int timeoutMilliseconds,
        bool captureOutput = true) =>
        ProcessRunner.Run(
            Path.Combine(_binDirectory, executable),
            arguments,
            timeoutMilliseconds: timeoutMilliseconds,
            captureOutput: captureOutput);

    private static string ReadLogTail(string path)
    {
        try
        {
            if (!File.Exists(path)) return string.Empty;
            return string.Join(Environment.NewLine, File.ReadAllLines(path).TakeLast(15));
        }
        catch
        {
            return string.Empty;
        }
    }
}
