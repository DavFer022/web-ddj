using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class ConfiguracionBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(15000);

        await bd.LimpiarAsync();
        await bd.CrearUsuarioAsync("Admin");

        _host = new AppHostBrowser();
        await _host.StartAsync(bd.CadenaConexion);
        await _host.IniciarSesionAsync(Page);
        _baseUrl = _host.BaseUrl;
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/inventario/configuracion");
        await Page.GetByRole(AriaRole.Heading, new() { Name = "Configuración" }).WaitForAsync();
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
    public async Task AgregarEditarYDesactivarUnaMarca()
    {
        await Page.GetByLabel("Nueva Marca").FillAsync("Marca Config Test");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Agregar" }).First.ClickAsync();
        await Page.GetByText("Se registró Marca.").WaitForAsync();

        var fila = Page.Locator(".mud-table-body tr")
            .Filter(new() { HasText = "Marca Config Test" }).First;
        await fila.GetByRole(AriaRole.Button, new() { Name = "Editar" }).ClickAsync();
        await Page.Locator(".mud-table-body tr input").First.FillAsync("Marca Config Editada");
        await Page.Locator(".mud-table-body tr")
            .GetByRole(AriaRole.Button, new() { Name = "Guardar" }).ClickAsync();
        await Page.GetByText("Se actualizó Marca.").WaitForAsync();

        var filaEditada = Page.Locator(".mud-table-body tr")
            .Filter(new() { HasText = "Marca Config Editada" }).First;
        await filaEditada.GetByRole(AriaRole.Button, new() { Name = "Desactivar" }).ClickAsync();
        await Page.GetByText("Se desactivó Marca.").WaitForAsync();
        await filaEditada.GetByText("Inactivo").WaitForAsync();

        await using var verificacion = bd.CrearContexto();
        var marca = await verificacion.Marcas.SingleAsync(m => m.Nombre == "Marca Config Editada");
        Assert.False(marca.Activo);
    }

    [Fact]
    public async Task LaBusquedaFiltraCadaPestanaPorNombre()
    {
        await Page.GetByLabel("Nueva Marca").FillAsync("Alfa");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Agregar" }).First.ClickAsync();
        await Page.GetByText("Se registró Marca.").WaitForAsync();
        await Page.GetByLabel("Nueva Marca").FillAsync("Beta");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Agregar" }).First.ClickAsync();
        await Page.GetByText("Beta").WaitForAsync();

        await Page.GetByText("Alfa").WaitForAsync();
        await Page.GetByText("Beta").WaitForAsync();
        await Page.GetByLabel("Buscar marcas").FillAsync("alf");
        try
        {
            await Page.WaitForFunctionAsync(
                "() => [...document.querySelectorAll('.mud-table-body tr')].some(r => r.textContent.includes('Alfa'))" +
                " && ![...document.querySelectorAll('.mud-table-body tr')].some(r => r.textContent.includes('Beta'))");
        }
        catch (TimeoutException ex)
        {
            var filas = await Page.Locator(".mud-table-body tr").AllInnerTextsAsync();
            throw new InvalidOperationException($"Filtro no aplicado. Filas: [{string.Join(" | ", filas)}]", ex);
        }

        await Page.GetByRole(AriaRole.Tab, new() { Name = "Tallas" }).ClickAsync();
        Assert.Equal(string.Empty, await Page.GetByLabel("Buscar tallas").InputValueAsync());
    }

    [Fact]
    public async Task LaPestanaDeTallasPermiteAgregarTallas()
    {
        await Page.GetByRole(AriaRole.Tab, new() { Name = "Tallas" }).ClickAsync();
        await Page.GetByLabel("Nueva Talla").FillAsync("TALLA-TEST");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Agregar" }).ClickAsync();
        await Page.GetByText("Se registró Talla.").WaitForAsync();

        await using var verificacion = bd.CrearContexto();
        Assert.True(await verificacion.Tallas.AnyAsync(t => t.Nombre == "TALLA-TEST" && t.Activo));
    }
}
