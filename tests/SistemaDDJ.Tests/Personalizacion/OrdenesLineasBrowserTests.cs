using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;

namespace SistemaDDJ.Tests.Personalizacion;

[Collection(ColeccionInventario.Nombre)]
public sealed class OrdenesLineasBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(30000);
        await bd.LimpiarAsync();
        var usuarioId = await bd.CrearUsuarioAsync();
        await bd.CrearClienteAsync("Cliente líneas");

        await using (var personalizacion = bd.CrearContextoPersonalizacion())
        {
            personalizacion.TecnicasPersonalizacion.Add(new TecnicaPersonalizacion { Nombre = "Sublimación" });
            await personalizacion.SaveChangesAsync();
        }

        await using (var inventario = bd.CrearContexto())
        {
            var categoria = new CategoriaArticulo { Nombre = "Tintas", Tipo = ArticuloTipo.INSUMO };
            inventario.CategoriasArticulo.Add(categoria);
            await inventario.SaveChangesAsync();
            var articulo = new Articulo
            {
                Codigo = "INS-001", Nombre = "Tinta blanca", Unidad = UnidadMedida.ML,
                CostoUnitario = 2m, CategoriaId = categoria.Id
            };
            inventario.Articulos.Add(articulo);
            await inventario.SaveChangesAsync();
            inventario.Insumos.Add(new Insumo { ArticuloId = articulo.Id, Descripcion = "Tinta para sublimación" });
            inventario.MovimientosInventario.Add(new MovimientoInventario
            {
                TipoMovimiento = TipoMovimientoInventario.ENTRADA,
                Motivo = MotivoMovimientoInventario.AJUSTE,
                OcurridoEn = DateTimeOffset.UtcNow,
                Notas = "Stock inicial",
                RegistradoPorUsuarioId = usuarioId,
                Detalles = [new DetalleMovimientoInventario { ArticuloId = articulo.Id, Cantidad = 10m, CostoUnitario = 2m }]
            });
            await inventario.SaveChangesAsync();
        }

        _host = new AppHostBrowser();
        await _host.StartAsync(bd.CadenaConexion);
        await _host.IniciarSesionAsync(Page);
        _baseUrl = _host.BaseUrl;
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/personalizacion/ordenes");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Nueva orden" }).ClickAsync();
    }

    public override async Task DisposeAsync()
    {
        try
        {
            if (_host is not null) await _host.DisposeAsync();
        }
        finally
        {
            await base.DisposeAsync();
        }
    }

    [Fact]
    public async Task LineasDeNuevaOrden_MuestranNombreDeTecnicasYDeInsumo()
    {
        await Page.GetByLabel("Técnicas").ClickAsync();
        await Page.Locator(".mud-popover .mud-list-item").Filter(new() { HasText = "Sublimación" }).First.ClickAsync();
        await Page.WaitForFunctionAsync(
            "() => [...document.querySelectorAll('input')].some(i => i.value && i.value.includes('Sublimación'))");

        var tecnicasTexto = await Page.GetByLabel("Técnicas").InputValueAsync();
        Assert.Contains("Sublimación", tecnicasTexto);
        Assert.DoesNotContain("1", tecnicasTexto.Trim());

        var insumo = Page.GetByLabel("Insumo previsto (opcional)");
        await insumo.FillAsync("Tinta blanca");
        var opcion = Page.Locator(".mud-popover .mud-list-item").Filter(new() { HasText = "Tinta blanca" }).First;
        await opcion.WaitForAsync();
        await opcion.ClickAsync();

        await Page.WaitForFunctionAsync(
            "() => [...document.querySelectorAll('input')].some(i => i.value === 'Tinta blanca')");
        Assert.Equal("Tinta blanca", await insumo.InputValueAsync());
    }
}
