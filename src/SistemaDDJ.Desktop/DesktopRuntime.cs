using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SistemaDDJ.Web;
using SistemaDDJ.Web.Infrastructure.Persistence;

namespace SistemaDDJ.Desktop;

// Arranca PostgreSQL embebido (salvo conexión externa de desarrollo), aplica
// migraciones en orden con respaldo previo, levanta el host web en loopback
// y expone la URL local que consume la ventana WebView2.
public sealed class DesktopRuntime
{
    private readonly WebApplication _app;
    private readonly PostgresServer? _postgres;
    private bool _stopped;

    private DesktopRuntime(WebApplication app, string url, PostgresServer? postgres)
    {
        _app = app;
        Url = url;
        _postgres = postgres;
    }

    public string Url { get; }

    public static async Task<DesktopRuntime> StartAsync(
        DesktopPaths paths,
        DesktopLog log,
        CancellationToken cancellationToken = default)
    {
        PostgresServer? postgres = null;
        string connectionString;
        var databaseCreated = false;

        var externalConnection = Environment.GetEnvironmentVariable("DDJ_EXTERNAL_CONNECTION");
        if (!string.IsNullOrWhiteSpace(externalConnection))
        {
            connectionString = externalConnection;
            log.Info("Usando cadena de conexión externa (DDJ_EXTERNAL_CONNECTION).");
        }
        else
        {
            var config = DesktopConfig.LoadOrCreate(paths.ConfigFile, log);
            postgres = new PostgresServer(paths, config, log);
            postgres.Start();
            try
            {
                databaseCreated = await postgres.EnsureDatabaseAsync(cancellationToken);
            }
            catch
            {
                postgres.Stop();
                throw;
            }

            connectionString = postgres.ConnectionString;
        }

        WebApplication? app = null;
        try
        {
            app = DdjWebApplication.Create([], new DdjWebOptions
            {
                ConnectionString = connectionString,
                ImageStorageRootPath = paths.Images,
                Url = "http://127.0.0.1:0",
                EnvironmentName = "Production",
                ContentRootPath = AppContext.BaseDirectory,
                UseHttpsRedirection = false
            });

            var pending = await DatabaseMigrator.GetPendingMigrationsAsync(app.Services, cancellationToken);
            if (pending.Count > 0)
            {
                if (postgres is not null && !databaseCreated)
                {
                    log.Info($"Hay {pending.Count} migraciones pendientes; creando respaldo previo.");
                    await postgres.BackupBeforeMigrationAsync(cancellationToken);
                }

                log.Info("Aplicando migraciones: " + string.Join(", ", pending));
                await DatabaseMigrator.MigrateAsync(app.Services, cancellationToken);
                log.Info("Migraciones aplicadas.");
            }
            else
            {
                log.Info("Sin migraciones pendientes.");
            }

            await app.StartAsync(cancellationToken);
            var url = GetLocalUrl(app);
            log.Info($"Aplicación web iniciada en {url}");
            return new DesktopRuntime(app, url, postgres);
        }
        catch
        {
            if (app is not null)
            {
                try { await app.DisposeAsync(); } catch { /* limpieza best effort */ }
            }

            postgres?.Stop();
            throw;
        }
    }

    public async Task StopAsync()
    {
        if (_stopped) return;
        _stopped = true;
        try
        {
            await _app.StopAsync();
        }
        finally
        {
            await _app.DisposeAsync();
            NpgsqlConnection.ClearAllPools();
            _postgres?.Stop();
        }
    }

    public ValueTask DisposeAsync() => new(StopAsync());

    private static string GetLocalUrl(WebApplication app)
    {
        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses;
        var address = addresses?.FirstOrDefault() ?? app.Urls.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(address))
            throw new InvalidOperationException("No se pudo determinar la URL local de la aplicación.");
        return address;
    }
}
