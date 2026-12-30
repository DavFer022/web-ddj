using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Features.ComplementosProducto;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class ComplementosProductoTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private InventarioDbContext _db = null!;

    public async Task InitializeAsync()
    {
        _db = bd.CrearContexto();
        await bd.LimpiarAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public async Task RegistrarListarActualizarYCambiarEstadoParaCadaTipo()
    {
        var registrar = new RegistrarComplementoProducto.Handler(_db);
        var marca = await registrar.HandleAsync(new(TipoComplementoProducto.MARCA, "Jordan"));
        var talla = await registrar.HandleAsync(new(TipoComplementoProducto.TALLA, "M"));
        var color = await registrar.HandleAsync(new(TipoComplementoProducto.COLOR, "Rojo"));
        var genero = await registrar.HandleAsync(new(TipoComplementoProducto.GENERO, "Unisex"));

        Assert.True(marca.Exitoso && talla.Exitoso && color.Exitoso && genero.Exitoso);
        var listado = await new ListarComplementosProducto.Handler(_db)
            .HandleAsync(new ListarComplementosProducto.Consulta(SoloActivos: false));
        Assert.Equal(4, listado.Count);

        var duplicado = await registrar.HandleAsync(new(TipoComplementoProducto.MARCA, " jordan "));
        Assert.False(duplicado.Exitoso);

        var actualizado = await new ActualizarComplementoProducto.Handler(_db)
            .HandleAsync(new(TipoComplementoProducto.TALLA, talla.Id!.Value, "L"));
        Assert.True(actualizado.Exitoso, string.Join(" | ", actualizado.Errores));

        var desactivado = await new CambiarEstadoComplementoProducto.Handler(_db)
            .HandleAsync(new(TipoComplementoProducto.COLOR, color.Id!.Value, Activo: false));
        Assert.True(desactivado.Exitoso, string.Join(" | ", desactivado.Errores));
        Assert.False((await _db.Colores.SingleAsync()).Activo);

        var reactivado = await new CambiarEstadoComplementoProducto.Handler(_db)
            .HandleAsync(new(TipoComplementoProducto.COLOR, color.Id!.Value, Activo: true));
        Assert.True(reactivado.Exitoso, string.Join(" | ", reactivado.Errores));
        Assert.True((await _db.Colores.SingleAsync()).Activo);
        Assert.Equal("L", (await _db.Tallas.SingleAsync()).Nombre);
    }
}
