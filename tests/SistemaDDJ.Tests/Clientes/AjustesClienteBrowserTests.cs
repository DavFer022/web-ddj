using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Tests.Clientes;

[Collection(ColeccionInventario.Nombre)]
public sealed class AjustesClienteBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;
    private Guid _clienteId;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(45000);
        await bd.LimpiarAsync();
        var usuarioId = await bd.CrearUsuarioAsync();
        _clienteId = await bd.CrearClienteAsync("Cliente Ajustes");

        await using (var inventario = bd.CrearContexto())
        {
            var categoria = new CategoriaArticulo { Nombre = "Camisas", Tipo = ArticuloTipo.PRODUCTO };
            inventario.CategoriasArticulo.Add(categoria);
            await inventario.SaveChangesAsync();
            var articulo = new Articulo
            {
                Codigo = "AJU-001", Nombre = "Camisa ajuste", Unidad = UnidadMedida.UNIDAD,
                CostoUnitario = 10m, CategoriaId = categoria.Id
            };
            inventario.Articulos.Add(articulo);
            await inventario.SaveChangesAsync();
            inventario.Productos.Add(new Producto
            {
                ArticuloId = articulo.Id, Sku = "CAM-0001", PrecioVenta = 25m
            });
            inventario.MovimientosInventario.Add(new MovimientoInventario
            {
                TipoMovimiento = TipoMovimientoInventario.SALIDA,
                Motivo = MotivoMovimientoInventario.VENTA,
                OcurridoEn = DateTimeOffset.UtcNow,
                Referencia = "VTA-AJU-001",
                ClienteId = _clienteId,
                RegistradoPorUsuarioId = usuarioId,
                Detalles =
                [
                    new DetalleMovimientoInventario
                    {
                        ArticuloId = articulo.Id, Cantidad = 2m, CostoUnitario = 10m, PrecioUnitario = 25m
                    }
                ]
            });
            await inventario.SaveChangesAsync();
        }

        await using (var clientes = bd.CrearContextoClientes())
        {
            clientes.BeneficiosFidelidad.Add(new BeneficioFidelidad { Nombre = "Taza Ajuste", CostoPuntos = 10 });
            await clientes.SaveChangesAsync();
        }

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
    public async Task FichaTienePestañaDeRegistroDePuntosYModalConProductosVendidos()
    {
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/clientes");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Ficha", Exact = true }).WaitForAsync();
        Assert.Equal(0, await Page.GetByRole(AriaRole.Link, new() { Name = "Ver ficha" }).CountAsync());

        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/clientes/ficha/{_clienteId}");
        await Page.GetByRole(AriaRole.Tab, new() { Name = "Fidelidad" }).ClickAsync();
        Assert.Equal(0, await Page.GetByLabel("Puntos a acumular").CountAsync());

        await Page.GetByRole(AriaRole.Tab, new() { Name = "Registro de puntos" }).ClickAsync();
        await Page.GetByLabel("Puntos a acumular").WaitForAsync();
        Assert.Equal("number", await Page.GetByLabel("Variación (+ o -)").GetAttributeAsync("type"));

        await Page.GetByRole(AriaRole.Tab, new() { Name = "Compras" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Ver productos" }).ClickAsync();
        await Page.Locator(".mud-dialog").WaitForAsync();
        await Page.Locator(".mud-dialog").GetByText("Camisa ajuste").WaitForAsync();
        var dialogo = await Page.Locator(".mud-dialog").InnerTextAsync();
        Assert.Contains("Camisa ajuste", dialogo);
        Assert.Contains("CAM-0001", dialogo);
        Assert.Contains("$50.00", dialogo);

        await Page.Locator(".mud-dialog").GetByRole(AriaRole.Button, new() { Name = "Cerrar" }).ClickAsync();
    }

    [Fact]
    public async Task RegistroDePuntosPermiteBuscarClienteEscribiendoTexto()
    {
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/clientes/beneficios");
        var autocompletado = Page.Locator(".mud-autocomplete input").First;
        await autocompletado.WaitForAsync();
        await autocompletado.FillAsync("Ajustes");
        var opcion = Page.Locator(".mud-popover .mud-list-item").Filter(new() { HasText = "Cliente Ajustes" }).First;
        await opcion.WaitForAsync();
        await opcion.ClickAsync();
        await Page.WaitForFunctionAsync(
            "() => document.querySelector('.mud-autocomplete input')?.value?.includes('Cliente Ajustes')");

        await Page.GetByLabel("Variación de puntos (+ o -)").FillAsync("12");
        await Page.GetByLabel("Motivo").FillAsync("Prueba autocompletado");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Registrar movimiento" }).ClickAsync();
        await Page.GetByText("Saldo actual: 12 puntos").WaitForAsync();

        await using var verificacion = bd.CrearContextoClientes();
        var movimiento = await verificacion.MovimientosFidelidadCliente.SingleAsync(m => m.ClienteId == _clienteId);
        Assert.Equal(12, movimiento.VariacionPuntos);
    }
}
