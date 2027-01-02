using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class VentasNuevoClienteBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(30000);
        await bd.LimpiarAsync();
        await bd.CrearUsuarioAsync();
        _host = new AppHostBrowser();
        await _host.StartAsync(bd.CadenaConexion);
        await _host.IniciarSesionAsync(Page);
        _baseUrl = _host.BaseUrl;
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
    public async Task NuevoClienteDesdeVentas_SeRegistraYSeleccionaSinSalirDeLaPagina()
    {
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/inventario/ventas");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Nuevo cliente" }).ClickAsync();
        await Page.Locator(".mud-dialog").WaitForAsync();

        await Page.Locator(".mud-dialog").GetByLabel("Nombre").FillAsync("Cliente Modal");
        await Page.Locator(".mud-dialog").GetByLabel("Apellido").FillAsync("Ventas");
        await Page.Locator(".mud-dialog").GetByLabel("Correo").FillAsync("modal@correo.com");
        await Page.Locator(".mud-dialog").GetByLabel("Teléfono").FillAsync("0414-9990000");
        await Page.Locator(".mud-dialog").GetByRole(AriaRole.Button, new() { Name = "Guardar cliente" }).ClickAsync();

        await Page.WaitForFunctionAsync("() => !document.querySelector('.mud-dialog')");
        await Page.WaitForFunctionAsync(
            "() => [...document.querySelectorAll('input')].some(i => i.value && i.value.includes('Cliente Modal'))");
        Assert.Equal($"{_baseUrl}/inventario/ventas", Page.Url);
        Assert.Contains("Cliente Modal", await Page.GetByLabel("Cliente (opcional)").InputValueAsync());

        await using var verificacion = bd.CrearContextoClientes();
        var cliente = await verificacion.Clientes.SingleAsync(c => c.Nombre == "Cliente Modal");
        Assert.Equal("Ventas", cliente.Apellido);
        Assert.Equal("modal@correo.com", cliente.Correo);
    }

    [Fact]
    public async Task Dashboard_CuentaLosCincoInsumosCompartiendoCategoria()
    {
        await using (var db = bd.CrearContexto())
        {
            var categoria = new CategoriaArticulo { Nombre = "Insumos", Tipo = ArticuloTipo.INSUMO };
            db.CategoriasArticulo.Add(categoria);
            await db.SaveChangesAsync();
            for (var i = 1; i <= 5; i++)
            {
                var articulo = new Articulo
                {
                    Codigo = $"INS-{i:D3}", Nombre = $"Insumo {i}", Unidad = UnidadMedida.UNIDAD,
                    CostoUnitario = 2m, CategoriaId = categoria.Id
                };
                db.Articulos.Add(articulo);
                await db.SaveChangesAsync();
                db.Insumos.Add(new Insumo { ArticuloId = articulo.Id, Descripcion = $"Insumo {i}" });
            }
            await db.SaveChangesAsync();
        }

        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/inventario");
        var tarjeta = await Page.Locator(".metric-card.metric-success").InnerTextAsync();
        Assert.Contains("Insumos de taller", tarjeta);
        Assert.Contains("5", tarjeta);
    }
}
