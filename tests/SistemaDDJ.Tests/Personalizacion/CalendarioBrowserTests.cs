using System.Globalization;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;

namespace SistemaDDJ.Tests.Personalizacion;

[Collection(ColeccionPersonalizacion.Nombre)]
public sealed class CalendarioBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;
    private DateTime _fechaEntrega;
    private string _numeroOrden = string.Empty;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(15000);

        await bd.LimpiarAsync();
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente calendario navegador");
        _fechaEntrega = DateTime.Today.AddDays(10);

        await using (var db = bd.CrearContextoPersonalizacion())
        {
            var orden = new OrdenServicio
            {
                Estado = EstadoOrdenServicio.PENDIENTE,
                SolicitadoEn = DateTimeOffset.UtcNow,
                VenceEn = new DateTimeOffset(
                    DateTime.SpecifyKind(_fechaEntrega.Date.AddHours(18), DateTimeKind.Unspecified),
                    TimeSpan.Zero),
                TotalCotizado = 75m,
                ClienteId = clienteId,
                CreadoPorUsuarioId = usuarioId,
                Notas = "Notas de la orden de prueba"
            };
            orden.Detalles.Add(new DetalleOrdenServicio
            {
                Articulo = "Franela",
                Descripcion = "Estampado de prueba",
                Cantidad = 2m,
                PrecioUnitario = 25m,
                Notas = "Talla M"
            });
            db.OrdenesServicio.Add(orden);
            await db.SaveChangesAsync();
            _numeroOrden = orden.NumeroOrden;
        }

        _host = new AppHostBrowser();
        await _host.StartAsync(bd.CadenaConexion);
        await _host.IniciarSesionAsync(Page);
        _baseUrl = _host.BaseUrl;
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/personalizacion");
        await Page.Locator(".calendario-grid").WaitForAsync();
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
    public async Task CreateOrderFabIsDisabledUntilACalendarDayIsSelected()
    {
        var fab = Page.Locator(".sticky-fab");
        Assert.True(await fab.IsDisabledAsync());

        var celda = CeldaDeLaOrden();
        await celda.Locator(".mud-typography-caption").First.ClickAsync();
        await EsperarSeleccionAsync();

        await AssertClassContainsAsync(celda, "calendario-celda-seleccionada");
        Assert.False(await fab.IsDisabledAsync());
        Assert.Equal(1, await Page.Locator(".calendario-celda-seleccionada").CountAsync());
    }

    [Fact]
    public async Task FabOpensTheExistingOrderFormWithTheSelectedDeliveryDate()
    {
        await CeldaDeLaOrden().Locator(".mud-typography-caption").First.ClickAsync();
        await EsperarSeleccionAsync();
        await Page.Locator(".sticky-fab").ClickAsync();
        await Page.WaitForFunctionAsync(
            $"() => location.href.includes('/personalizacion/ordenes?fecha={_fechaEntrega:yyyy-MM-dd}')");

        Assert.Contains($"/personalizacion/ordenes?fecha={_fechaEntrega:yyyy-MM-dd}", Page.Url);
        await Page.GetByText("Nueva orden de servicio").WaitForAsync();

        var valor = await Page.GetByLabel("Fecha de entrega").InputValueAsync();
        Assert.True(EsFechaEntrega(valor), $"La fecha mostrada '{valor}' no corresponde a {_fechaEntrega:yyyy-MM-dd}.");
    }

    [Fact]
    public async Task ClickingAnOrderShowsItsDetailWithoutLeavingTheCalendar()
    {
        var pedido = Page.Locator(".calendario-pedido").Filter(new() { HasText = _numeroOrden });
        await pedido.ClickAsync();

        var dialog = Page.Locator(".mud-dialog");
        await dialog.WaitForAsync();
        var texto = await dialog.InnerTextAsync();
        Assert.Contains(_numeroOrden, texto);
        Assert.Contains("Estampado de prueba", texto);
        Assert.Contains("Franela", texto);
        Assert.EndsWith("/personalizacion", Page.Url);
    }

    [Fact]
    public async Task OrdersPageWithoutQueryKeepsItsOriginalFormBehavior()
    {
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/personalizacion/ordenes");
        var nuevaOrden = Page.GetByRole(AriaRole.Button, new() { Name = "Nueva orden" });
        await nuevaOrden.WaitForAsync();
        Assert.Equal(0, await Page.GetByText("Nueva orden de servicio").CountAsync());

        await nuevaOrden.ClickAsync();
        await Page.GetByText("Nueva orden de servicio").WaitForAsync();
        var valor = await Page.GetByLabel("Fecha de entrega").InputValueAsync();
        Assert.False(EsFechaEntrega(valor));
        Assert.True(EsFechaParseable(valor), $"Fecha inesperada: {valor}");
    }

    private ILocator CeldaDeLaOrden() =>
        Page.Locator(".calendario-celda").Filter(new() { HasText = _numeroOrden });

    private Task EsperarSeleccionAsync() => Page.WaitForFunctionAsync(
        "() => !!document.querySelector('.calendario-celda-seleccionada')");

    private async Task AssertClassContainsAsync(ILocator locator, string clase)
    {
        var clases = await locator.GetAttributeAsync("class") ?? string.Empty;
        Assert.Contains(clase, clases);
    }

    private bool EsFechaEntrega(string valor) =>
        IntentarParsearFecha(valor, out var fecha) && fecha.Date == _fechaEntrega.Date;

    private static bool EsFechaParseable(string valor) => IntentarParsearFecha(valor, out _);

    private static bool IntentarParsearFecha(string valor, out DateTime fecha)
    {
        string[] formatos = ["d/M/yyyy", "dd/MM/yyyy", "M/d/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"];
        foreach (var formato in formatos)
        {
            if (DateTime.TryParseExact(valor, formato, CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha))
                return true;
        }
        fecha = default;
        return false;
    }
}
