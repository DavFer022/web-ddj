using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;

namespace SistemaDDJ.Tests.Acceso;

[Collection(ColeccionInventario.Nombre)]
public sealed class AccesoBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await bd.LimpiarAsync();
        _host = new AppHostBrowser();
        await _host.StartAsync(bd.CadenaConexion);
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
    public async Task Usuarios_OjoDeContrasena_MuestraYOculta()
    {
        await _host!.IniciarSesionAsync(Page);
        await AppHostBrowser.IrAAsync(Page, $"{_host.BaseUrl}/acceso/usuarios");
        var contrasena = Page.GetByLabel("Contraseña", new() { Exact = true });
        Assert.Equal("password", await contrasena.GetAttributeAsync("type"));
        var ojo = Page.GetByRole(AriaRole.Button, new() { Name = "Mostrar contraseña" }).First;
        await ojo.ClickAsync();
        Assert.Equal("text", await contrasena.GetAttributeAsync("type"));
    }
}
