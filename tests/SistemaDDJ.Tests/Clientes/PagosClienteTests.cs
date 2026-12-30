using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Modules.Acceso.Data;
using SistemaDDJ.Web.Modules.Acceso.Features;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Clientes.Features;
using SistemaDDJ.Web.Modules.Clientes.Features.ConsultarFichaCliente;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarMovimientoCuenta;
using SistemaDDJ.Web.Modules.Clientes.PublicApi;
using SistemaDDJ.Web.Modules.Inventario.Features;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CrearOrdenServicio;

namespace SistemaDDJ.Tests.Clientes;

[Collection(ColeccionInventario.Nombre)]
public sealed class PagosClienteTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private ClientesDbContext _clientes = null!;
    private AccesoDbContext _acceso = null!;

    public async Task InitializeAsync()
    {
        _clientes = bd.CrearContextoClientes();
        _acceso = bd.CrearContextoAcceso();
        await bd.LimpiarAsync();
    }

    public async Task DisposeAsync()
    {
        await _clientes.DisposeAsync();
        await _acceso.DisposeAsync();
    }

    [Fact]
    public async Task AbonosParcialesEnDistintasFechasYMetodos_AmortizanSaldo()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente abonos");
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuarioId, totalCotizado: 100m);
        var handler = new RegistrarMovimientoCuenta.Handler(_clientes, new AccesoPublicApi(_acceso));

        Assert.True((await handler.HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.CARGO, 100m, null, "ORD-1", null, null,
            ordenId, null, usuarioId))).Exitoso);

        var fecha1 = new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);
        var fecha2 = new DateTimeOffset(2026, 5, 10, 12, 30, 0, TimeSpan.Zero);
        Assert.True((await handler.HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.PAGO, 40m, "Efectivo", "REC-001", fecha1, "Primer abono",
            null, null, usuarioId))).Exitoso);
        Assert.True((await handler.HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.PAGO, 35m, "Transferencia", "TRF-002", fecha2, "Segundo abono",
            null, null, usuarioId))).Exitoso);

        var ficha = await new ConsultarFichaCliente.Handler(_clientes).HandleAsync(
            new ConsultarFichaCliente.Consulta(clienteId));
        Assert.Equal(25m, ficha!.SaldoPendiente);
        Assert.Equal(3, ficha.MovimientosCuenta.Count);
        var pagos = ficha.MovimientosCuenta.Where(m => m.TipoMovimiento == TipoMovimientoCuenta.PAGO).ToList();
        Assert.Equal(2, pagos.Count);
        Assert.Contains(pagos, p => p.MetodoPago == "Efectivo" && p.Referencia == "REC-001" && p.OcurridoEn == fecha1);
        Assert.Contains(pagos, p => p.MetodoPago == "Transferencia" && p.Referencia == "TRF-002" && p.OcurridoEn == fecha2);
    }

    [Fact]
    public async Task PagoSuperiorAlSaldo_SinConfirmacion_RechazaYNoModificaCuenta()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente sobrepago");
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuarioId, totalCotizado: 50m);
        var handler = new RegistrarMovimientoCuenta.Handler(_clientes, new AccesoPublicApi(_acceso));
        Assert.True((await handler.HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.CARGO, 50m, null, null, null, null,
            ordenId, null, usuarioId))).Exitoso);

        var resultado = await handler.HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.PAGO, 60m, "Efectivo", null, null, null,
            null, null, usuarioId));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("supera el saldo pendiente", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, await _clientes.MovimientosCuentaCliente.CountAsync());
        Assert.Equal(50m, (await new ConsultarFichaCliente.Handler(_clientes)
            .HandleAsync(new ConsultarFichaCliente.Consulta(clienteId)))!.SaldoPendiente);
    }

    [Fact]
    public async Task PagoSuperiorAlSaldo_ConConfirmacionExpresa_RegistraSaldoAFavor()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente confirmación");
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuarioId, totalCotizado: 50m);
        var handler = new RegistrarMovimientoCuenta.Handler(_clientes, new AccesoPublicApi(_acceso));
        Assert.True((await handler.HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.CARGO, 50m, null, null, null, null,
            ordenId, null, usuarioId))).Exitoso);

        var resultado = await handler.HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.PAGO, 65m, "Pago móvil", "PM-001", null, null,
            null, null, usuarioId, ConfirmarSobrepago: true));

        Assert.True(resultado.Exitoso, string.Join(" ", resultado.Errores));
        var ficha = await new ConsultarFichaCliente.Handler(_clientes).HandleAsync(
            new ConsultarFichaCliente.Consulta(clienteId));
        Assert.Equal(-15m, ficha!.SaldoPendiente);
    }

    [Fact]
    public async Task FormalizarOrden_NotaDelPagoInicialMuestraLaReferenciaDeLaOrden()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente nota");
        var ahora = DateTimeOffset.UtcNow;
        var handler = new CrearOrdenServicio.Handler(
            bd.CrearContextoPersonalizacion(), new AccesoPublicApi(_acceso),
            new ClientesPublicApi(_clientes), new InventarioPublicApi(bd.CrearContexto()));

        var resultado = await handler.HandleAsync(new CrearOrdenServicio.Command(
            clienteId, usuarioId, ahora, ahora.AddDays(3), null, 60m, "Efectivo", null,
            [new CrearOrdenServicio.Linea("Franela", false, "Estampado", 1m, 100m, null, [], null)]));

        Assert.True(resultado.Exitoso, string.Join(" ", resultado.Errores));
        var pago = await _clientes.MovimientosCuentaCliente.SingleAsync(
            m => m.TipoMovimiento == TipoMovimientoCuenta.PAGO);
        Assert.Equal($"Pago inicial de la orden {resultado.NumeroOrden}", pago.Notas);
        Assert.DoesNotContain(resultado.OrdenId!.Value.ToString(), pago.Notas ?? string.Empty);
    }

    [Theory]
    [InlineData(49d, false, "50%")]
    [InlineData(50d, true, null)]
    [InlineData(75d, true, null)]
    public async Task FormalizarOrden_PagoInicialValidaMinimo50PorCiento(
        double pagoInicialDouble, bool esperadoExitoso, string? mensajeEsperado)
    {
        var pagoInicial = (decimal)pagoInicialDouble;
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente orden");
        var ahora = DateTimeOffset.UtcNow;
        var handler = new CrearOrdenServicio.Handler(
            bd.CrearContextoPersonalizacion(), new AccesoPublicApi(_acceso),
            new ClientesPublicApi(_clientes), new InventarioPublicApi(bd.CrearContexto()));

        var resultado = await handler.HandleAsync(new CrearOrdenServicio.Command(
            clienteId, usuarioId, ahora, ahora.AddDays(5), null, pagoInicial, "Efectivo", null,
            [new CrearOrdenServicio.Linea("Franela", false, "Estampado", 2m, 50m, null, [], null)]));

        Assert.Equal(esperadoExitoso, resultado.Exitoso);
        if (mensajeEsperado is not null)
        {
            Assert.Contains(resultado.Errores, e => e.Contains(mensajeEsperado, StringComparison.OrdinalIgnoreCase));
            Assert.Equal(0, await _clientes.MovimientosCuentaCliente.CountAsync());
        }
        else
        {
            var movimientos = await _clientes.MovimientosCuentaCliente.ToListAsync();
            Assert.Equal(2, movimientos.Count);
            Assert.Single(movimientos, m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO && m.Monto == 100m);
            Assert.Single(movimientos, m => m.TipoMovimiento == TipoMovimientoCuenta.PAGO && m.Monto == pagoInicial);
            var ficha = await new ConsultarFichaCliente.Handler(_clientes).HandleAsync(
                new ConsultarFichaCliente.Consulta(clienteId));
            Assert.Equal(100m - pagoInicial, ficha!.SaldoPendiente);
        }
    }
}
