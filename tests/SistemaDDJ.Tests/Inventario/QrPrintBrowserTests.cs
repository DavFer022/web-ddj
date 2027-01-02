using System.Text;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class QrPrintBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;

    public override BrowserNewContextOptions ContextOptions() => new()
    {
        ColorScheme = ColorScheme.Dark
    };

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await bd.LimpiarAsync();
        _host = new AppHostBrowser();
        await _host.StartAsync(bd.CadenaConexion);
        await _host.IniciarSesionAsync(Page);
        _baseUrl = _host.BaseUrl;
        await CrearProductoAsync();

        await Page.AddInitScriptAsync("window.__ddjPrintCalls = 0; window.print = () => window.__ddjPrintCalls++;");
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/inventario/productos/qr");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Ver etiqueta" }).WaitForAsync();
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
    public async Task QrDialogPrintsOnlyTheCodeAndKeepsTheLightPaletteAfterPreview()
    {
        Assert.True(await Page.EvaluateAsync<bool>(
            "() => matchMedia('(prefers-color-scheme: dark)').matches"));
        var appBar = Page.Locator(".mud-appbar");
        var etiquetaButton = Page.GetByRole(AriaRole.Button, new() { Name = "Ver etiqueta" });
        var initialColor = await appBar.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor");
        Assert.Equal("rgb(15, 76, 129)", initialColor);
        var initialButtonColor = await etiquetaButton.EvaluateAsync<string>(
            "element => getComputedStyle(element).borderTopColor");
        Assert.Equal("rgb(15, 76, 129)", initialButtonColor);

        await etiquetaButton.ClickAsync();
        var dialog = Page.Locator(".mud-dialog");
        await dialog.WaitForAsync();

        var qr = dialog.Locator(".qr-print-image");
        await qr.WaitForAsync();
        Assert.True(await qr.IsVisibleAsync());
        var contenidoDialogo = await dialog.InnerTextAsync();
        Assert.DoesNotContain("Bolso de prueba", contenidoDialogo);
        Assert.DoesNotContain("SKU-PLAYWRIGHT-001", contenidoDialogo);
        Assert.Contains("Imprimir", contenidoDialogo, StringComparison.OrdinalIgnoreCase);

        await Page.EvaluateAsync("() => { window.__ddjPrintCalls = 0; window.print = () => window.__ddjPrintCalls++; }");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Imprimir" }).ClickAsync();
        await Page.WaitForFunctionAsync("() => window.__ddjPrintCalls === 1");

        await Page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });
        Assert.True(await qr.IsVisibleAsync());
        Assert.False(await Page.Locator(".qr-print-actions").IsVisibleAsync());
        Assert.False(await Page.Locator(".mud-table-root").IsVisibleAsync());
        var pdf = await Page.PdfAsync(new PagePdfOptions { PrintBackground = true, PreferCSSPageSize = true });
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));

        await Page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Screen });
        var colorAfterPreview = await appBar.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor");
        Assert.Equal(initialColor, colorAfterPreview);
    }

    private async Task CrearProductoAsync()
    {
        await using var db = bd.CrearContexto();
        var categoria = new CategoriaArticulo
        {
            Nombre = "Playwright QR",
            Tipo = ArticuloTipo.PRODUCTO
        };
        db.CategoriasArticulo.Add(categoria);
        await db.SaveChangesAsync();

        var articulo = new Articulo
        {
            Codigo = "PW-QR-001",
            Nombre = "Bolso de prueba",
            Unidad = UnidadMedida.UNIDAD,
            CostoUnitario = 5m,
            CategoriaId = categoria.Id
        };
        db.Articulos.Add(articulo);
        await db.SaveChangesAsync();
        db.Productos.Add(new Producto
        {
            ArticuloId = articulo.Id,
            Sku = "SKU-PLAYWRIGHT-001",
            PrecioVenta = 15.75m
        });
        await db.SaveChangesAsync();
    }

}
