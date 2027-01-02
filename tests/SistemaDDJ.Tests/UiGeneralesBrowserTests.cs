using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;

namespace SistemaDDJ.Tests;

[Collection(ColeccionInventario.Nombre)]
public sealed class UiGeneralesBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(15000);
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
    public async Task AvisosFlotantesPermanecenVisiblesAlDesplazarseYInputsTienenTipoCorrecto()
    {
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/clientes");
        await Page.GetByText("Nuevo cliente").WaitForAsync();

        Assert.Equal("email", await Page.GetByLabel("Correo").GetAttributeAsync("type"));
        Assert.Equal("tel", await Page.GetByLabel("Teléfono").GetAttributeAsync("type"));

        await Page.GetByLabel("Nombre").FillAsync("Cliente Flotante");
        await Page.GetByLabel("Apellido").FillAsync("Prueba");
        await Page.GetByLabel("Correo").FillAsync("flotante@correo.com");
        await Page.GetByLabel("Teléfono").FillAsync("0414-1234567");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Guardar cliente" }).ClickAsync();

        await Page.GetByText("Cliente registrado.").WaitForAsync();
        await Page.EvaluateAsync("() => window.scrollTo(0, document.body.scrollHeight)");
        await Page.WaitForTimeoutAsync(200);

        var aviso = Page.Locator(".avisos-flotantes .mud-alert").First;
        var posicion = await aviso.EvaluateAsync<string>(
            "el => { const r = el.getBoundingClientRect(); return JSON.stringify({ top: r.top, position: getComputedStyle(el.parentElement).position }); }");
        Assert.Contains("\"position\":\"fixed\"", posicion);
        var top = double.Parse(posicion.Split("\"top\":")[1].Split(',')[0],
            System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(top, 0, 120);

        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/clientes/beneficios");
        await Page.GetByLabel("Costo en puntos").WaitForAsync();
        Assert.Equal("number", await Page.GetByLabel("Costo en puntos").GetAttributeAsync("type"));
    }
}
