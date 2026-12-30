using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SistemaDDJ.Web.Infrastructure.Persistence;
using SistemaDDJ.Web.Infrastructure.Persistence.Integracion;
using SistemaDDJ.Web.Modules.Acceso;
using SistemaDDJ.Web.Modules.Clientes;
using SistemaDDJ.Web.Modules.Inventario;
using SistemaDDJ.Web.Modules.Notificaciones;
using SistemaDDJ.Web.Modules.Personalizacion;
using SistemaDDJ.Web.Modules.Personalizacion.Data;

namespace SistemaDDJ.Tests.Infrastructure;

public sealed class DatabaseMigratorTests
{
    private const string Variable = "DDJ_TEST_CONNECTION";
    private const string MigracionPendientePersonalizacion = "20261128230136_ActualizarDetalleOrdenServicio";

    [Fact]
    public async Task MigrateAsync_AplicaTodasLasMigracionesEnOrdenYEsIdempotente()
    {
        var cadenaBase = Environment.GetEnvironmentVariable(Variable)
            ?? throw new InvalidOperationException(
                $"Define la variable de entorno {Variable} con una cadena de conexión a una base '*_tests'.");
        var nombreBase = $"web_ddj_mig_{Guid.NewGuid():N}_tests";
        var cadena = new NpgsqlConnectionStringBuilder(cadenaBase) { Database = nombreBase }.ConnectionString;

        await CrearBaseAsync(cadenaBase, nombreBase);
        try
        {
            await using var provider = CrearProveedor(cadena);

            var pendientesIniciales = await DatabaseMigrator.GetPendingMigrationsAsync(provider);
            Assert.NotEmpty(pendientesIniciales);
            Assert.Contains(pendientesIniciales, p => p.Contains("PersonalizacionDbContext:" + MigracionPendientePersonalizacion));

            await DatabaseMigrator.MigrateAsync(provider);

            var pendientesFinales = await DatabaseMigrator.GetPendingMigrationsAsync(provider);
            Assert.Empty(pendientesFinales);

            await using (var scope = provider.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PersonalizacionDbContext>();
                var aplicadas = await db.Database.GetAppliedMigrationsAsync();
                Assert.Contains(MigracionPendientePersonalizacion, aplicadas);
                Assert.Equal(0, await ContarColumnaAsync(db, "personalizacion", "orden_servicio", "asignado_a_usuario_id"));
                Assert.Equal(1, await ContarColumnaAsync(db, "personalizacion", "detalle_orden_servicio", "articulo"));
            }

            await DatabaseMigrator.MigrateAsync(provider);
            Assert.Empty(await DatabaseMigrator.GetPendingMigrationsAsync(provider));
        }
        finally
        {
            await EliminarBaseAsync(cadenaBase, nombreBase);
        }
    }

    private static ServiceProvider CrearProveedor(string cadenaConexion)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services
            .AddAccesoModule(cadenaConexion)
            .AddClientesModule(cadenaConexion)
            .AddInventarioModule(cadenaConexion)
            .AddNotificacionesModule(cadenaConexion)
            .AddPersonalizacionModule(cadenaConexion)
            .AddModuleDbContext<IntegracionDbContext>(cadenaConexion, IntegracionDbContext.Schema);
        return services.BuildServiceProvider();
    }

    private static async Task<int> ContarColumnaAsync(DbContext db, string esquema, string tabla, string columna)
    {
        await using var conexion = new NpgsqlConnection(db.Database.GetConnectionString());
        await conexion.OpenAsync();
        await using var comando = conexion.CreateCommand();
        comando.CommandText =
            "SELECT count(*) FROM information_schema.columns " +
            "WHERE table_schema = @esquema AND table_name = @tabla AND column_name = @columna";
        var pEsquema = comando.CreateParameter();
        pEsquema.ParameterName = "esquema";
        pEsquema.Value = esquema;
        comando.Parameters.Add(pEsquema);
        var pTabla = comando.CreateParameter();
        pTabla.ParameterName = "tabla";
        pTabla.Value = tabla;
        comando.Parameters.Add(pTabla);
        var pColumna = comando.CreateParameter();
        pColumna.ParameterName = "columna";
        pColumna.Value = columna;
        comando.Parameters.Add(pColumna);
        return Convert.ToInt32(await comando.ExecuteScalarAsync());
    }

    private static async Task CrearBaseAsync(string cadenaBase, string nombre)
    {
        var administracion = new NpgsqlConnectionStringBuilder(cadenaBase) { Database = "postgres" };
        await using var conexion = new NpgsqlConnection(administracion.ConnectionString);
        await conexion.OpenAsync();
        await using var crear = new NpgsqlCommand($"CREATE DATABASE \"{nombre}\"", conexion);
        await crear.ExecuteNonQueryAsync();
    }

    private static async Task EliminarBaseAsync(string cadenaBase, string nombre)
    {
        NpgsqlConnection.ClearAllPools();
        var administracion = new NpgsqlConnectionStringBuilder(cadenaBase) { Database = "postgres" };
        await using var conexion = new NpgsqlConnection(administracion.ConnectionString);
        await conexion.OpenAsync();
        await using (var terminar = new NpgsqlCommand(
            "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = @nombre AND pid <> pg_backend_pid()",
            conexion))
        {
            terminar.Parameters.AddWithValue("nombre", nombre);
            await terminar.ExecuteNonQueryAsync();
        }

        await using var eliminar = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{nombre}\"", conexion);
        await eliminar.ExecuteNonQueryAsync();
    }
}
