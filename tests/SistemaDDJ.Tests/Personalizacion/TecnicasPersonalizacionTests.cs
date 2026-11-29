using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ActualizarTecnica;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CambiarEstadoTecnica;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ListarTecnicas;
using SistemaDDJ.Web.Modules.Personalizacion.Features.RegistrarTecnica;
using SistemaDDJ.Web.Modules.Personalizacion.Data;

namespace SistemaDDJ.Tests.Personalizacion;

[Collection(ColeccionPersonalizacion.Nombre)]
public sealed class TecnicasPersonalizacionTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private PersonalizacionDbContext _db = null!;

    public async Task InitializeAsync()
    {
        _db = bd.CrearContextoPersonalizacion();
        await bd.LimpiarAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public async Task RegistrarTecnica_CreaTecnicaActiva()
    {
        var resultado = await new RegistrarTecnica.Handler(_db).HandleAsync(
            new RegistrarTecnica.Command("Sublimación", "Transferencia sobre poliéster"));

        Assert.True(resultado.Exitoso);
        var tecnica = await _db.TecnicasPersonalizacion.SingleAsync();
        Assert.Equal("Sublimación", tecnica.Nombre);
        Assert.True(tecnica.Activo);
    }

    [Fact]
    public async Task RegistrarTecnica_RechazaNombreDuplicadoSinDistinguirMayusculas()
    {
        var handler = new RegistrarTecnica.Handler(_db);
        await handler.HandleAsync(new RegistrarTecnica.Command("DTF", null));

        var resultado = await handler.HandleAsync(new RegistrarTecnica.Command(" dtf ", null));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("nombre"));
        Assert.Equal(1, await _db.TecnicasPersonalizacion.CountAsync());
    }

    [Fact]
    public async Task RegistrarTecnica_RechazaNombreVacio()
    {
        var resultado = await new RegistrarTecnica.Handler(_db).HandleAsync(
            new RegistrarTecnica.Command("   ", null));

        Assert.False(resultado.Exitoso);
        Assert.Equal(0, await _db.TecnicasPersonalizacion.CountAsync());
    }

    [Fact]
    public async Task ActualizarTecnica_ModificaNombreYDescripcion()
    {
        var registrar = await new RegistrarTecnica.Handler(_db).HandleAsync(
            new RegistrarTecnica.Command("Vinil", null));

        var resultado = await new ActualizarTecnica.Handler(_db).HandleAsync(
            new ActualizarTecnica.Command(registrar.TecnicaId!.Value, "Vinil textil", "Corte y prensado"));

        Assert.True(resultado.Exitoso);
        var tecnica = await _db.TecnicasPersonalizacion.SingleAsync();
        Assert.Equal("Vinil textil", tecnica.Nombre);
        Assert.Equal("Corte y prensado", tecnica.Descripcion);
    }

    [Fact]
    public async Task ActualizarTecnica_RechazaNombreDeOtraTecnica()
    {
        var dtf = await new RegistrarTecnica.Handler(_db).HandleAsync(new RegistrarTecnica.Command("DTF", null));
        await new RegistrarTecnica.Handler(_db).HandleAsync(new RegistrarTecnica.Command("Sublimación", null));

        var resultado = await new ActualizarTecnica.Handler(_db).HandleAsync(
            new ActualizarTecnica.Command(dtf.TecnicaId!.Value, "SUBLIMACIÓN", null));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("nombre"));
    }

    [Fact]
    public async Task CambiarEstadoTecnica_DesactivaYExcluyeDeListadoActivo()
    {
        var registrar = await new RegistrarTecnica.Handler(_db).HandleAsync(
            new RegistrarTecnica.Command("Sublimación", null));

        var resultado = await new CambiarEstadoTecnica.Handler(_db).HandleAsync(
            new CambiarEstadoTecnica.Command(registrar.TecnicaId!.Value, Activo: false));

        Assert.True(resultado.Exitoso);
        await using var verificacion = bd.CrearContextoPersonalizacion();
        Assert.False((await verificacion.TecnicasPersonalizacion.SingleAsync()).Activo);
        Assert.Empty(await new ListarTecnicas.Handler(verificacion).HandleAsync(new ListarTecnicas.Consulta(SoloActivas: true)));
        Assert.Single(await new ListarTecnicas.Handler(verificacion).HandleAsync(new ListarTecnicas.Consulta(SoloActivas: false)));
    }
}

[CollectionDefinition(Nombre, DisableParallelization = true)]
public sealed class ColeccionPersonalizacion : ICollectionFixture<BaseDatosPruebaInventario>
{
    public const string Nombre = "Base de datos de personalización";
}
