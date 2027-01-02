using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SkiaSharp;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class ImagenesBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;
    private string _raiz = string.Empty;
    private string _almacen = string.Empty;
    private string _archivoRojo = string.Empty;
    private string _archivoAzul = string.Empty;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(12000);

        await bd.LimpiarAsync();
        _raiz = Path.Combine(Path.GetTempPath(), $"ddj-img-browser-{Guid.NewGuid():N}");
        _almacen = Path.Combine(_raiz, "almacen");
        Directory.CreateDirectory(_almacen);
        _archivoRojo = Path.Combine(_raiz, "rojo.png");
        _archivoAzul = Path.Combine(_raiz, "azul.png");
        await File.WriteAllBytesAsync(_archivoRojo, CrearPng(new SKColor(220, 20, 20)));
        await File.WriteAllBytesAsync(_archivoAzul, CrearPng(new SKColor(20, 60, 220)));

        await using (var db = bd.CrearContexto())
        {
            var baseCategoria = new CategoriaArticulo
            {
                Nombre = "Accesorios",
                Tipo = ArticuloTipo.PRODUCTO
            };
            db.CategoriasArticulo.Add(baseCategoria);
            await db.SaveChangesAsync();

            var subcategoria = new CategoriaArticulo
            {
                Nombre = "Tazas de prueba",
                Tipo = ArticuloTipo.PRODUCTO,
                CategoriaPadreId = baseCategoria.Id
            };
            db.CategoriasArticulo.Add(subcategoria);
            await db.SaveChangesAsync();

            var articulo = new Articulo
            {
                Codigo = "IMG-BROWSER-001",
                Nombre = "Taza con imagen",
                Unidad = UnidadMedida.UNIDAD,
                CostoUnitario = 3m,
                CategoriaId = subcategoria.Id
            };
            db.Articulos.Add(articulo);
            await db.SaveChangesAsync();
            db.Productos.Add(new Producto
            {
                ArticuloId = articulo.Id,
                Sku = "TAZ-0001",
                PrecioVenta = 9m
            });
            await db.SaveChangesAsync();
        }

        _host = new AppHostBrowser();
        await _host.StartAsync(bd.CadenaConexion,
            new Dictionary<string, string> { ["ImageStorage__RootPath"] = _almacen });
        _baseUrl = _host.BaseUrl;
        await _host.IniciarSesionAsync(Page);
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/inventario");
        await FilaProducto().WaitForAsync();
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
            if (Directory.Exists(_raiz)) Directory.Delete(_raiz, recursive: true);
        }
    }

    [Fact]
    public async Task RegistrarCambiarYEliminarImagen_ConVistaPreviaEnLaFilaDelCatalogo()
    {
        Assert.Equal(0, await FilaProducto().Locator("img.catalogo-imagen").CountAsync());

        var urlPrimera = await SubirImagenYGuardarAsync(_archivoRojo);
        var srcFilaPrimera = await FilaProducto().Locator("img.catalogo-imagen").GetAttributeAsync("src");
        Assert.Equal(urlPrimera, srcFilaPrimera);
        Assert.Equal(200, (await Page.APIRequest.GetAsync(_baseUrl + srcFilaPrimera)).Status);

        var urlSegunda = await SubirImagenYGuardarAsync(_archivoAzul, urlPrimera);
        Assert.NotEqual(urlPrimera, urlSegunda);
        Assert.Equal(urlSegunda, await FilaProducto().Locator("img.catalogo-imagen").GetAttributeAsync("src"));

        await AbrirModalAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Eliminar imagen" }).ClickAsync();
        await GuardarYCerrarModalAsync();

        Assert.Equal(0, await FilaProducto().Locator("img.catalogo-imagen").CountAsync());
        Assert.Equal(404, (await Page.APIRequest.GetAsync(_baseUrl + urlSegunda)).Status);
        Assert.Empty(Directory.GetFiles(_almacen));
    }

    private ILocator FilaProducto() =>
        Page.Locator(".mud-table-body tr").Filter(new() { HasText = "IMG-BROWSER-001" }).First;

    private async Task AbrirModalAsync()
    {
        await FilaProducto().GetByRole(AriaRole.Button, new() { Name = "Editar artículo" }).ClickAsync();
        await Page.Locator(".mud-dialog").WaitForAsync();
    }

    private async Task<string> SubirImagenYGuardarAsync(string archivo, string? srcAnterior = null)
    {
        await AbrirModalAsync();
        await Page.Locator("#imagen-producto-upload").SetInputFilesAsync(archivo);
        await Page.WaitForFunctionAsync(
            srcAnterior is null
                ? "() => !!document.querySelector('.mud-dialog img.catalogo-imagen-grande')"
                : $"() => document.querySelector('.mud-dialog img.catalogo-imagen-grande')?.getAttribute('src') !== '{srcAnterior}'");
        var src = await Page.Locator(".mud-dialog img.catalogo-imagen-grande").GetAttributeAsync("src");
        Assert.NotNull(src);
        Assert.Contains("/inventario/imagenes/", src);
        await GuardarYCerrarModalAsync();
        return src;
    }

    private async Task GuardarYCerrarModalAsync()
    {
        await Page.Locator(".mud-dialog")
            .GetByRole(AriaRole.Button, new() { Name = "Guardar cambios" })
            .ClickAsync();
        await Page.WaitForFunctionAsync("() => !document.querySelector('.mud-dialog')");
    }

    private static byte[] CrearPng(SKColor color)
    {
        using var bitmap = new SKBitmap(24, 24);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(color);
        using var imagen = SKImage.FromBitmap(bitmap);
        using var datos = imagen.Encode(SKEncodedImageFormat.Png, 100);
        return datos!.ToArray();
    }
}
