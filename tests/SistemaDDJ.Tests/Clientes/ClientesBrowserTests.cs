using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Modules.Acceso.Features;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Clientes.Features;
using SistemaDDJ.Web.Modules.Clientes.Features.ConsultarFichaCliente;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarMovimientoCuenta;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarMovimientoFidelidad;

namespace SistemaDDJ.Tests.Clientes;

[Collection(ColeccionInventario.Nombre)]
public sealed class ClientesBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private AppHostBrowser? _host;
    private string _baseUrl = string.Empty;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.SetDefaultTimeout(30000);
        await bd.LimpiarAsync();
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
    public async Task AltaBusquedaEdicionYBajaLogica_FuncionanEnNavegador()
    {
        await bd.CrearClienteAsync("Otro Cliente");
        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/clientes");
        await Page.GetByText("Nuevo cliente").WaitForAsync();

        await Page.GetByLabel("Nombre").FillAsync("Cliente Browser");
        await Page.GetByLabel("Apellido").FillAsync("Gómez");
        await Page.GetByLabel("Correo").FillAsync("cb@correo.com");
        await Page.GetByLabel("Teléfono").FillAsync("0414-0001111");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Guardar cliente" }).ClickAsync();
        await Page.GetByText("Cliente registrado.").WaitForAsync();
        await Page.GetByText("Cliente Browser").WaitForAsync();

        await Page.GetByLabel("Buscar cliente").FillAsync("0414-0001111");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Buscar" }).ClickAsync();
        await Page.GetByText("Cliente Browser").WaitForAsync();
        await Page.WaitForFunctionAsync(
            "() => ![...document.querySelectorAll('tr')].some(r => r.textContent.includes('Otro Cliente'))");
        Assert.Equal(0, await Page.GetByText("Otro Cliente").CountAsync());

        var fila = Page.Locator("tr").Filter(new() { HasText = "Cliente Browser" });
        await fila.GetByRole(AriaRole.Button, new() { Name = "Editar cliente" }).ClickAsync();
        await Page.GetByLabel("Nombre").FillAsync("Cliente Editado");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Guardar cliente" }).ClickAsync();
        await Page.GetByText("Cliente actualizado.").WaitForAsync();
        await using (var verificacion = bd.CrearContextoClientes())
        {
            var nombres = await verificacion.Clientes.Select(c => c.Nombre).ToListAsync();
            Assert.True(nombres.Contains("Cliente Editado"), string.Join(" | ", nombres));
        }
        await Page.WaitForFunctionAsync(
            "() => [...document.querySelectorAll('tr')].some(r => r.textContent.includes('Cliente Editado'))");
        await Page.GetByText("Cliente Editado").WaitForAsync();

        await Page.Locator("tr").Filter(new() { HasText = "Cliente Editado" })
            .GetByRole(AriaRole.Button, new() { Name = "Cambiar estado cliente" }).ClickAsync();
        await Page.GetByText("Cliente desactivado.").WaitForAsync();

        await using var db = bd.CrearContextoClientes();
        var cliente = await db.Clientes.SingleAsync(c => c.Nombre == "Cliente Editado");
        Assert.False(cliente.Activo);
        Assert.Equal("Gómez", cliente.Apellido);
        Assert.Equal("cb@correo.com", cliente.Correo);
    }

    [Fact]
    public async Task FichaIntegral_ControlaSobrepagoYCanjeConHistorial()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Ficha Browser");
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuarioId, totalCotizado: 100m);
        await using (var db = bd.CrearContextoClientes())
        {
            db.MovimientosCuentaCliente.Add(new MovimientoCuentaCliente
            {
                TipoMovimiento = TipoMovimientoCuenta.CARGO, Monto = 100m,
                OcurridoEn = DateTimeOffset.UtcNow, ClienteId = clienteId,
                OrdenServicioId = ordenId, RegistradoPorUsuarioId = usuarioId
            });
            db.BeneficiosFidelidad.Add(new BeneficioFidelidad { Nombre = "Taza Browser", CostoPuntos = 20 });
            await db.SaveChangesAsync();
        }
        int beneficioId;
        await using (var db = bd.CrearContextoClientes())
        {
            beneficioId = (await db.BeneficiosFidelidad.SingleAsync()).Id;
        }
        await using (var db = bd.CrearContextoClientes())
        {
            var usuario = new AccesoPublicApi(bd.CrearContextoAcceso());
            await new RegistrarMovimientoFidelidad.Handler(db, usuario).HandleAsync(
                new RegistrarMovimientoFidelidad.Command(
                    clienteId, OperacionFidelidad.ACUMULAR, 30, "Compra inicial", null, usuarioId, null));
        }

        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/clientes/ficha/{clienteId}");
        await Page.GetByText("Saldo pendiente").WaitForAsync();
        await Page.GetByText("$100.00").First.WaitForAsync();

        await Page.GetByLabel("Monto del pago").FillAsync("150");
        await Page.GetByLabel("Método de pago").FillAsync("Efectivo");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Registrar pago" }).ClickAsync();
        await Page.GetByText("supera el saldo pendiente").WaitForAsync();
        await using (var db = bd.CrearContextoClientes())
        {
            Assert.Equal(1, await db.MovimientosCuentaCliente.CountAsync());
        }

        await Page.GetByLabel("Confirmar sobrepago (deja saldo a favor)").CheckAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Registrar pago" }).ClickAsync();
        await Page.GetByText("Pago registrado.").WaitForAsync();
        await using (var db = bd.CrearContextoClientes())
        {
            Assert.Equal(2, await db.MovimientosCuentaCliente.CountAsync());
            var ficha = await new ConsultarFichaCliente.Handler(db).HandleAsync(
                new ConsultarFichaCliente.Consulta(clienteId));
            Assert.Equal(-50m, ficha!.SaldoPendiente);
        }

        await Page.GetByRole(AriaRole.Tab, new() { Name = "Fidelidad" }).ClickAsync();
        await Page.GetByText("Saldo actual: 30 puntos").WaitForAsync();
        await Page.GetByRole(AriaRole.Tab, new() { Name = "Registro de puntos" }).ClickAsync();
        await Page.GetByLabel("Beneficio activo").ClickAsync();
        await Page.Locator(".mud-popover .mud-list-item").Filter(new() { HasText = "Taza Browser" }).First.ClickAsync();
        await Page.GetByLabel("Motivo del canje").FillAsync("Canje de prueba");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Canjear" }).ClickAsync();
        await Page.GetByText("Beneficio canjeado.").WaitForAsync();
        await Page.GetByRole(AriaRole.Tab, new() { Name = "Fidelidad" }).ClickAsync();
        await Page.GetByText("Saldo actual: 10 puntos").WaitForAsync();
        await using (var db = bd.CrearContextoClientes())
        {
            var canje = await db.MovimientosFidelidadCliente.SingleAsync(m => m.BeneficioFidelidadId == beneficioId);
            Assert.Equal(-20, canje.VariacionPuntos);
        }
    }

    [Fact]
    public async Task CatalogoBeneficiosYAjusteCompensatorio_RegistranMovimientosSinBorrarHistorial()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente puntos browser");
        _ = usuarioId;

        await AppHostBrowser.IrAAsync(Page, $"{_baseUrl}/clientes/beneficios");
        await Page.GetByText("Nuevo beneficio").WaitForAsync();

        await Page.GetByLabel("Nombre del beneficio").FillAsync("Descuento Browser");
        await Page.GetByLabel("Costo en puntos").FillAsync("15");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Guardar beneficio" }).ClickAsync();
        await Page.GetByText("Beneficio registrado.").WaitForAsync();
        await Page.GetByText("Descuento Browser").WaitForAsync();

        await Page.GetByLabel("Variación de puntos (+ o -)").FillAsync("25");
        await Page.GetByLabel("Motivo").FillAsync("Compra de prueba");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Registrar movimiento" }).ClickAsync();
        await Page.GetByText("Saldo actual: 25 puntos").WaitForAsync();

        await Page.GetByLabel("Operación").ClickAsync();
        await Page.Locator(".mud-popover .mud-list-item").Filter(new() { HasText = "Ajuste / reversión" }).First.ClickAsync();
        await Page.GetByLabel("Variación de puntos (+ o -)").FillAsync("-5");
        await Page.GetByLabel("Motivo").FillAsync("Corrección por error");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Registrar movimiento" }).ClickAsync();
        await Page.GetByText("Saldo actual: 20 puntos").WaitForAsync();
        await using (var db = bd.CrearContextoClientes())
        {
            var movimientos = await db.MovimientosFidelidadCliente
                .Where(m => m.ClienteId == clienteId).ToListAsync();
            Assert.Equal(2, movimientos.Count);
            Assert.Contains(movimientos, m => m.VariacionPuntos == 25);
            Assert.Contains(movimientos, m => m.VariacionPuntos == -5 && m.Motivo == "Corrección por error");
        }
    }
}
