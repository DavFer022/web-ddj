using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaDDJ.Web.Infrastructure.Persistence.Integracion;
using SistemaDDJ.Web.Modules.Acceso.Data;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Notificaciones.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Data;

namespace SistemaDDJ.Web.Infrastructure.Persistence;

// Aplica las migraciones en el orden documentado en README.md. El orden importa:
// Integración retira la FK de asignado_a_usuario_id antes de que Personalización
// elimine la columna, y en una base nueva la migración inicial de Personalización
// debe correr antes de Integración.
public static class DatabaseMigrator
{
    public const string MigracionInicialPersonalizacion = "20261109043421_InitialCreate";

    private static readonly Type[] TodosLosContextos =
    [
        typeof(AccesoDbContext),
        typeof(InventarioDbContext),
        typeof(PersonalizacionDbContext),
        typeof(ClientesDbContext),
        typeof(NotificacionesDbContext),
        typeof(IntegracionDbContext)
    ];

    public static async Task<IReadOnlyList<string>> GetPendingMigrationsAsync(
        IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        var pendientes = new List<string>();
        foreach (var tipoContexto in TodosLosContextos)
        {
            await using var scope = services.CreateAsyncScope();
            var db = (DbContext)scope.ServiceProvider.GetRequiredService(tipoContexto);
            var migraciones = await db.Database.GetPendingMigrationsAsync(cancellationToken);
            pendientes.AddRange(migraciones.Select(migracion => $"{tipoContexto.Name}:{migracion}"));
        }

        return pendientes;
    }

    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await MigrarContextoAsync<AccesoDbContext>(services, cancellationToken);
        await MigrarContextoAsync<InventarioDbContext>(services, cancellationToken);
        await MigrarHastaInicialPersonalizacionAsync(services, cancellationToken);
        await MigrarContextoAsync<ClientesDbContext>(services, cancellationToken);
        await MigrarContextoAsync<NotificacionesDbContext>(services, cancellationToken);
        await MigrarContextoAsync<IntegracionDbContext>(services, cancellationToken);
        await MigrarContextoAsync<PersonalizacionDbContext>(services, cancellationToken);
    }

    private static async Task MigrarHastaInicialPersonalizacionAsync(
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PersonalizacionDbContext>();
        var aplicadas = await db.Database.GetAppliedMigrationsAsync(cancellationToken);
        if (!aplicadas.Contains(MigracionInicialPersonalizacion, StringComparer.Ordinal))
        {
            await db.Database.MigrateAsync(MigracionInicialPersonalizacion, cancellationToken);
        }
    }

    private static async Task MigrarContextoAsync<TContext>(
        IServiceProvider services,
        CancellationToken cancellationToken)
        where TContext : DbContext
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();
        await db.Database.MigrateAsync(cancellationToken);
    }
}
