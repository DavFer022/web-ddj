using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class ComprasBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(15000);

        await bd.LimpiarAsync();
        var usuarioId = await bd.CrearUsuarioAsync("Admin");
        _ = usuarioId;

        await using (var db = bd.CrearContexto())
        {
            db.Proveedores.Add(new Proveedor
            {
                RazonSocial = "Proveedor compras navegador",
                Activo = true
            });

            var categoriaProducto = new CategoriaArticulo
            {
                Nombre = "Categoría compras navegador",
                Tipo = ArticuloTipo.PRODUCTO
            };
            db.CategoriasArticulo.Add(categoriaProducto);
            await db.SaveChangesAsync();

            var articulo = new Articulo
            {
                Codigo = "CMP-PROD-001",
                Nombre = "Artículo compras navegador",
                Unidad = UnidadMedida.UNIDAD,
                CostoUnitario = 4.50m,
                CategoriaId = categoriaProducto.Id
            };
            db.Articulos.Add(articulo);
            await db.SaveChangesAsync();

            db.Productos.Add(new Producto
            {
                ArticuloId = articulo.Id,
                Sku = "SKU-COMPRA-001",
                PrecioVenta = 12m
            });
            await db.SaveChangesAsync();

            var categoriaInsumo = new CategoriaArticulo
            {
                Nombre = "Categoría insumos compras navegador",
                Tipo = ArticuloTipo.INSUMO
            };
            db.CategoriasArticulo.Add(categoriaInsumo);
            await db.SaveChangesAsync();

            var insumo = new Articulo
            {
                Codigo = "CMP-INS-001",
                Nombre = "Insumo compras navegador",
                Unidad = UnidadMedida.HOJA,
                CostoUnitario = 0.30m,
                CategoriaId = categoriaInsumo.Id
            };
            db.Articulos.Add(insumo);
            await db.SaveChangesAsync();
            db.Insumos.Add(new Insumo
            {
                ArticuloId = insumo.Id,
                Descripcion = "Insumo de compras navegador"
            });
            await db.SaveChangesAsync();
        }

        _host = new AppHostBrowser();
        await _host.StartAsync(bd.CadenaConexion);
        await _host.IniciarSesionAsync(Page);
        _baseUrl = _host.BaseUrl;
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/inventario/compras");
        await Page.GetByPlaceholder("Escriba para buscar proveedor...").WaitForAsync();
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
    public async Task GuardarRegistraLaCompraYLaMuestraEnElHistorial()
    {
        await SeleccionarAsync(
            Page.GetByPlaceholder("Escriba para buscar proveedor..."),
            "Proveedor compras navegador");
        await SeleccionarAsync(
            Page.GetByPlaceholder("Escriba código o nombre del artículo..."),
            "CMP-PROD-001");

        var fila = Page.Locator(".mud-table-body tr").First;
        await Page.WaitForFunctionAsync(
            "() => Number([...document.querySelectorAll('.mud-table-body tr:first-child input')][2]?.value) === 4.5");
        await fila.Locator("input").Nth(1).FillAsync("5");
        await Page.WaitForFunctionAsync(
            "() => [...document.querySelectorAll('.mud-table-body tr:first-child input')][1]?.value === '5'");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Guardar" }).ClickAsync();
        try
        {
            await Page.GetByText("registrada con 1 línea(s)").WaitForAsync();
        }
        catch (TimeoutException ex)
        {
            var alertas = await Page.Locator(".mud-alert").AllInnerTextsAsync();
            throw new InvalidOperationException(
                $"La compra no se registró. Alertas: [{string.Join(" | ", alertas)}]", ex);
        }

        await using var verificacion = bd.CrearContexto();
        var movimiento = await verificacion.MovimientosInventario
            .Include(m => m.Detalles)
            .SingleAsync(m => m.Motivo == MotivoMovimientoInventario.COMPRA);
        Assert.Equal(5m, Assert.Single(movimiento.Detalles).Cantidad);
        Assert.Contains("CMP-PROD-001", await Page.ContentAsync());
    }

    [Fact]
    public async Task FiltroPorTipoOcultaLosArticulosDelOtroTipo()
    {
        var campoArticulo = Page.GetByPlaceholder("Escriba código o nombre del artículo...");

        await SeleccionarFiltroAsync("Insumos");
        await campoArticulo.PressSequentiallyAsync("CMP-PROD-001", new() { Delay = 30 });
        await EsperarQueNoAparezcaAsync("CMP-PROD-001");
        Assert.Equal(0, await OpcionesConAsync("CMP-PROD-001").CountAsync());

        await campoArticulo.FillAsync(string.Empty);
        await SeleccionarFiltroAsync("Productos");
        await campoArticulo.PressSequentiallyAsync("CMP-INS-001", new() { Delay = 30 });
        await EsperarQueNoAparezcaAsync("CMP-INS-001");
        Assert.Equal(0, await OpcionesConAsync("CMP-INS-001").CountAsync());
    }

    [Fact]
    public async Task GuardarConCantidadSinArticuloMuestraErrorClaroYNoRegistra()
    {
        await SeleccionarAsync(
            Page.GetByPlaceholder("Escriba para buscar proveedor..."),
            "Proveedor compras navegador");

        var fila = Page.Locator(".mud-table-body tr").First;
        await fila.Locator("input").Nth(1).FillAsync("5");
        await fila.Locator("input").Nth(2).FillAsync("4.5");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Guardar" }).ClickAsync();
        await Page.GetByText("Selecciona un artículo válido").WaitForAsync();

        await using var verificacion = bd.CrearContexto();
        Assert.Equal(0, await verificacion.MovimientosInventario.CountAsync());
    }

    private ILocator OpcionesConAsync(string codigo) =>
        Page.Locator(".mud-popover .mud-list-item").Filter(new() { HasText = codigo });

    private async Task EsperarQueNoAparezcaAsync(string codigo) =>
        await Page.WaitForFunctionAsync(
            $"() => ![...document.querySelectorAll('.mud-popover .mud-list-item')].some(e => e.textContent.includes('{codigo}'))");

    private async Task SeleccionarFiltroAsync(string etiqueta)
    {
        await Page.GetByLabel("Tipo de artículo").ClickAsync();
        await Page.Locator(".mud-popover .mud-list-item")
            .Filter(new() { HasText = etiqueta })
            .First
            .ClickAsync();
    }

    private async Task SeleccionarAsync(ILocator campo, string textoQueCoincide)
    {
        await campo.PressSequentiallyAsync(textoQueCoincide, new() { Delay = 30 });
        var opcion = Page.Locator(".mud-popover .mud-list-item")
            .Filter(new() { HasText = textoQueCoincide });
        await opcion.First.WaitForAsync();
        await opcion.First.ClickAsync();
    }
}
