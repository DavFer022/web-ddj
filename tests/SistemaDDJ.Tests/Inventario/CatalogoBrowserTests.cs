using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class CatalogoBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(15000);

        await bd.LimpiarAsync();
        await using (var db = bd.CrearContexto())
        {
            var ropa = await CrearBaseAsync(db, "Ropa");
            var accesorios = await CrearBaseAsync(db, "Accesorios");
            var brasier = await CrearSubcategoriaAsync(db, "Brasier", ropa.Id);
            _ = accesorios;

            var marca = new MarcaProducto { Nombre = "Jordan" };
            var talla = new TallaProducto { Nombre = "M" };
            var color = new ColorProducto { Nombre = "Rojo" };
            var genero = new GeneroProducto { Nombre = "Femenino" };
            db.Marcas.Add(marca);
            db.Tallas.Add(talla);
            db.Colores.Add(color);
            db.Generos.Add(genero);
            await db.SaveChangesAsync();

            var articulo = new Articulo
            {
                Codigo = "PRD-EDIT-001",
                Nombre = "Brasier inicial",
                Unidad = UnidadMedida.UNIDAD,
                CostoUnitario = 4.50m,
                CategoriaId = brasier.Id
            };
            db.Articulos.Add(articulo);
            await db.SaveChangesAsync();
            db.Productos.Add(new Producto
            {
                ArticuloId = articulo.Id,
                Sku = "BRA-0001-JOR-M",
                PrecioVenta = 12m,
                Descripcion = "Brasier de algodón",
                MarcaId = marca.Id,
                TallaId = talla.Id,
                ColorId = color.Id,
                GeneroId = genero.Id
            });
            await db.SaveChangesAsync();
        }

        _host = new AppHostBrowser();
        await _host.StartAsync(bd.CadenaConexion);
        await _host.IniciarSesionAsync(Page);
        _baseUrl = _host.BaseUrl;
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/inventario/catalogo");
        await Page.GetByText("Nuevo artículo").WaitForAsync();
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
    public async Task LosCamposDeRopaSoloAparecenConLaBaseRopa()
    {
        var baseArticulo = Page.GetByLabel("Categoría base").Nth(1);

        await SeleccionarAsync(baseArticulo, "Ropa");
        await Page.GetByLabel("Talla").WaitForAsync();
        Assert.Equal(1, await Page.GetByLabel("Color").CountAsync());
        Assert.Equal(1, await Page.GetByLabel("Género").CountAsync());

        await SeleccionarAsync(baseArticulo, "Accesorios");
        await Page.WaitForFunctionAsync(
            "() => ![...document.querySelectorAll('label')].some(e => e.textContent.trim() === 'Talla')");
        Assert.Equal(0, await Page.GetByLabel("Talla").CountAsync());
    }

    [Fact]
    public async Task EditarDesdeResumenAbreModalYConservaElSku()
    {
        Assert.Equal(0, await Page.GetByText("Artículos guardados").CountAsync());

        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/inventario");
        await Page.GetByText("PRD-EDIT-001").WaitForAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Editar artículo" }).First.ClickAsync();
        await Page.Locator(".mud-dialog").WaitForAsync();
        await Page.WaitForFunctionAsync(
            "() => [...document.querySelectorAll('.mud-dialog input')].some(i => i.value === 'BRA-0001-JOR-M')");

        Assert.Equal("BRA-0001-JOR-M", await Page.GetByLabel("SKU").InputValueAsync());
        await Page.GetByLabel("Nombre").FillAsync("Brasier editado");

        await Page.Locator(".mud-dialog").GetByRole(AriaRole.Button, new() { Name = "Guardar cambios" }).ClickAsync();
        await Page.GetByText("Brasier editado").WaitForAsync();

        await using var verificacion = bd.CrearContexto();
        var articulo = await verificacion.Articulos.SingleAsync();
        var producto = await verificacion.Productos.SingleAsync();
        Assert.Equal("Brasier editado", articulo.Nombre);
        Assert.Equal("BRA-0001-JOR-M", producto.Sku);
    }

    private async Task SeleccionarAsync(ILocator selector, string opcion)
    {
        await selector.ClickAsync();
        await Page.Locator(".mud-popover .mud-list-item")
            .Filter(new() { HasText = opcion })
            .First
            .ClickAsync();
    }

    private static async Task<CategoriaArticulo> CrearBaseAsync(
        SistemaDDJ.Web.Modules.Inventario.Data.InventarioDbContext db, string nombre)
    {
        var categoria = new CategoriaArticulo
        {
            Nombre = nombre,
            Tipo = ArticuloTipo.PRODUCTO
        };
        db.CategoriasArticulo.Add(categoria);
        await db.SaveChangesAsync();
        return categoria;
    }

    private static async Task<CategoriaArticulo> CrearSubcategoriaAsync(
        SistemaDDJ.Web.Modules.Inventario.Data.InventarioDbContext db, string nombre, int baseId)
    {
        var categoria = new CategoriaArticulo
        {
            Nombre = nombre,
            Tipo = ArticuloTipo.PRODUCTO,
            CategoriaPadreId = baseId
        };
        db.CategoriasArticulo.Add(categoria);
        await db.SaveChangesAsync();
        return categoria;
    }
}
