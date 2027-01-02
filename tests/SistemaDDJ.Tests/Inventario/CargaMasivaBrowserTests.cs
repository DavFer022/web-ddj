using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class CargaMasivaBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(12000);
        await bd.LimpiarAsync();
        await bd.CrearUsuarioAsync();

        await using (var db = bd.CrearContexto())
        {
            db.CategoriasArticulo.AddRange(
                new CategoriaArticulo { Nombre = "Ropa", Tipo = ArticuloTipo.PRODUCTO },
                new CategoriaArticulo { Nombre = "Accesorios", Tipo = ArticuloTipo.PRODUCTO },
                new CategoriaArticulo { Nombre = "Higiene", Tipo = ArticuloTipo.PRODUCTO });
            await db.SaveChangesAsync();
        }

        _host = new AppHostBrowser();
        await _host.StartAsync(bd.CadenaConexion);
        await _host.IniciarSesionAsync(Page);
        await AppHostBrowser.IrAAsync(Page, $"{_host.BaseUrl}/inventario/carga-masiva");
    }

    public override async Task DisposeAsync()
    {
        if (_host is not null) await _host.DisposeAsync();
        await base.DisposeAsync();
    }

    [Fact]
    public async Task ImportarArchivo_DesdeLaPagina_RegistraProductoYStockInicial()
    {
        var contenido = HojaCalculoPrueba.Construir([
            new("Ropa", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Tipo_Prenda"), ("D", "Color"), ("E", "Talla"),
                    ("F", "Marca"), ("G", "Descripcion"), ("H", "Genero"), ("J", "Precio_Venta"),
                    ("L", "Costo"), ("N", "Stock_Actual")),
                HojaCalculoPrueba.Fila(
                    ("B", "BRA-0001-JOR-M"), ("C", "Braga"), ("D", "Azul"), ("E", "M"),
                    ("F", "Jordan"), ("G", "Enterizo"), ("H", "F"), ("J", "20"), ("L", "10"), ("N", "2"))
            ]),
            new("Accesorios", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Sub_Categoría"), ("D", "Marca"),
                    ("G", "Precio_Venta"), ("I", "Costo"), ("K", "Stock_Actual"))
            ]),
            new("Higiene", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Sub_Categoria"), ("D", "Marca_H"),
                    ("H", "Precio_Venta"), ("J", "Costo"), ("L", "Stock_Actual"))
            ])
        ]);

        await Page.Locator("#hoja-calculo-upload").SetInputFilesAsync(new FilePayload
        {
            Name = "Inventario DDJ.xlsx",
            MimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            Buffer = contenido
        });
        try
        {
            await Page.GetByText("Archivo seleccionado: Inventario DDJ.xlsx").WaitForAsync();
        }
        catch (TimeoutException)
        {
            var cuerpo = await Page.Locator("body").InnerTextAsync();
            Assert.Fail($"El archivo no quedó seleccionado.\n{cuerpo}\n{await ObtenerSalidaDelHostAsync()}");
        }

        await Page.GetByRole(AriaRole.Button, new() { Name = "Importar archivo" }).ClickAsync();

        await Page.WaitForFunctionAsync(
            "() => document.body.innerText.includes('Importación finalizada') || document.body.innerText.includes('Ocurrió un error inesperado')");
        var contenidoPagina = await Page.Locator("body").InnerTextAsync();
        if (contenidoPagina.Contains("Ocurrió un error inesperado", StringComparison.Ordinal))
        {
            Assert.Fail($"La página falló al importar:\n{contenidoPagina}\n{await ObtenerSalidaDelHostAsync()}");
        }

        Assert.Contains("Productos importados: 1", contenidoPagina);
        Assert.Contains("Stock inicial registrado: 2", contenidoPagina);

        await using var verificacion = bd.CrearContexto();
        var articulo = await verificacion.Articulos.SingleAsync();
        Assert.Equal("BRA-0001-JOR-M", articulo.Codigo);
        Assert.Equal(1, await verificacion.MovimientosInventario.CountAsync());
    }

    private async Task<string> ObtenerSalidaDelHostAsync()
    {
        var host = _host!;
        await host.DisposeAsync();
        _host = null;
        var salida = await host.ObtenerSalidaAsync();
        return salida.Length > 6000 ? salida[^6000..] : salida;
    }
}
