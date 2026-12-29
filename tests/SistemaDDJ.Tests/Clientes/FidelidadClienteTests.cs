using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Modules.Acceso.Data;
using SistemaDDJ.Web.Modules.Acceso.Features;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Clientes.Features;
using SistemaDDJ.Web.Modules.Clientes.Features.ActualizarBeneficio;
using SistemaDDJ.Web.Modules.Clientes.Features.CambiarEstadoBeneficio;
using SistemaDDJ.Web.Modules.Clientes.Features.ConsultarFichaCliente;
using SistemaDDJ.Web.Modules.Clientes.Features.ListarBeneficios;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarBeneficio;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarMovimientoFidelidad;

namespace SistemaDDJ.Tests.Clientes;

[Collection(ColeccionInventario.Nombre)]
public sealed class FidelidadClienteTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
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
    public async Task Beneficios_CrearEditarYDesactivar_ExigeCostoMayorACero()
    {
        var registrar = new RegistrarBeneficio.Handler(_clientes);
        var invalido = await registrar.HandleAsync(new RegistrarBeneficio.Command("Sin costo", null, 0));
        Assert.False(invalido.Exitoso);
        Assert.Contains(invalido.Errores, e => e.Contains("costo en puntos", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, await _clientes.BeneficiosFidelidad.CountAsync());

        var creado = await registrar.HandleAsync(new RegistrarBeneficio.Command("Taza gratis", "Canje de 50 puntos", 50));
        Assert.True(creado.Exitoso, string.Join(" ", creado.Errores));
        var id = creado.BeneficioId!.Value;

        var editado = await new ActualizarBeneficio.Handler(_clientes).HandleAsync(
            new ActualizarBeneficio.Command(id, "Taza premium", "Canje de 60 puntos", 60));
        Assert.True(editado.Exitoso, string.Join(" ", editado.Errores));
        var beneficio = await _clientes.BeneficiosFidelidad.SingleAsync();
        Assert.Equal("Taza premium", beneficio.Nombre);
        Assert.Equal("Canje de 60 puntos", beneficio.Descripcion);
        Assert.Equal(60, beneficio.CostoPuntos);

        Assert.True((await new CambiarEstadoBeneficio.Handler(_clientes)
            .HandleAsync(new CambiarEstadoBeneficio.Command(id, false))).Exitoso);
        Assert.False((await new ListarBeneficios.Handler(_clientes)
            .HandleAsync(new ListarBeneficios.Consulta(SoloActivos: true))).Any());
        Assert.Single(await new ListarBeneficios.Handler(_clientes)
            .HandleAsync(new ListarBeneficios.Consulta(SoloActivos: false)));
    }

    [Fact]
    public async Task AcumularPuntos_RegistraVariacionPositivaYMotivoObligatorio()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente puntos");
        var handler = HandlerFidelidad();

        var sinMotivo = await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.ACUMULAR, 20, "  ", null, usuarioId, null));
        Assert.False(sinMotivo.Exitoso);
        Assert.Equal(0, await _clientes.MovimientosFidelidadCliente.CountAsync());

        var resultado = await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.ACUMULAR, 20, "Compra de franelas", null, usuarioId, null));
        Assert.True(resultado.Exitoso, string.Join(" ", resultado.Errores));
        Assert.Equal(20, resultado.SaldoPuntos);

        var movimiento = await _clientes.MovimientosFidelidadCliente.SingleAsync();
        Assert.Equal(20, movimiento.VariacionPuntos);
        Assert.Equal("Compra de franelas", movimiento.Motivo);
        Assert.Null(movimiento.BeneficioFidelidadId);
        Assert.Equal(usuarioId, movimiento.RegistradoPorUsuarioId);
        Assert.Equal(7, movimiento.Id.Version);
    }

    [Fact]
    public async Task CanjearBeneficioActivo_DescuentaCostoExactoYAsociaBeneficio()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente canje");
        var beneficio = new BeneficioFidelidad { Nombre = "Taza DDJ", CostoPuntos = 30 };
        _clientes.BeneficiosFidelidad.Add(beneficio);
        await _clientes.SaveChangesAsync();

        var handler = HandlerFidelidad();
        Assert.True((await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.ACUMULAR, 50, "Compra", null, usuarioId, null))).Exitoso);

        var canje = await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.CANJEAR, 0, "Canje de taza", beneficio.Id, usuarioId, null));
        Assert.True(canje.Exitoso, string.Join(" ", canje.Errores));
        Assert.Equal(20, canje.SaldoPuntos);

        var movimiento = await _clientes.MovimientosFidelidadCliente
            .SingleAsync(m => m.BeneficioFidelidadId == beneficio.Id);
        Assert.Equal(-30, movimiento.VariacionPuntos);
        Assert.Equal("Canje de taza", movimiento.Motivo);
    }

    [Fact]
    public async Task CanjearConSaldoInsuficienteOBeneficioInactivo_RechazaSinInsertar()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente sin puntos");
        var activo = new BeneficioFidelidad { Nombre = "Activo", CostoPuntos = 30 };
        var inactivo = new BeneficioFidelidad { Nombre = "Inactivo", CostoPuntos = 5, Activo = false };
        _clientes.BeneficiosFidelidad.AddRange(activo, inactivo);
        await _clientes.SaveChangesAsync();

        var handler = HandlerFidelidad();
        var sinSaldo = await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.CANJEAR, 0, "Canje", activo.Id, usuarioId, null));
        Assert.False(sinSaldo.Exitoso);
        Assert.Contains(sinSaldo.Errores, e => e.Contains("saldo", StringComparison.OrdinalIgnoreCase));

        var inactivoResultado = await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.CANJEAR, 0, "Canje", inactivo.Id, usuarioId, null));
        Assert.False(inactivoResultado.Exitoso);
        Assert.Contains(inactivoResultado.Errores, e => e.Contains("inactivo", StringComparison.OrdinalIgnoreCase));

        Assert.Equal(0, await _clientes.MovimientosFidelidadCliente.CountAsync());
    }

    [Fact]
    public async Task AjusteCompensatorio_NoBorraHistorialYRegistraNuevoMovimientoConMotivo()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente ajuste");
        var beneficio = new BeneficioFidelidad { Nombre = "Beneficio", CostoPuntos = 20 };
        _clientes.BeneficiosFidelidad.Add(beneficio);
        await _clientes.SaveChangesAsync();

        var handler = HandlerFidelidad();
        var acumulacion = await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.ACUMULAR, 40, "Compra", null, usuarioId, null));
        var canje = await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.CANJEAR, 0, "Canje", beneficio.Id, usuarioId, null));
        Assert.True(acumulacion.Exitoso && canje.Exitoso);

        var sinMotivo = await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.AJUSTE, 20, "", null, usuarioId, null));
        Assert.False(sinMotivo.Exitoso);

        var reversoCanje = await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.AJUSTE, 20, "Reversión de canje aplicado por error", null, usuarioId, null));
        Assert.True(reversoCanje.Exitoso, string.Join(" ", reversoCanje.Errores));
        Assert.Equal(40, reversoCanje.SaldoPuntos);

        var correccionNegativa = await handler.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.AJUSTE, -15, "Corrección de acumulación duplicada", null, usuarioId, null));
        Assert.True(correccionNegativa.Exitoso, string.Join(" ", correccionNegativa.Errores));
        Assert.Equal(25, correccionNegativa.SaldoPuntos);

        var movimientos = await _clientes.MovimientosFidelidadCliente.ToListAsync();
        Assert.Equal(4, movimientos.Count);
        Assert.Contains(movimientos, m => m.VariacionPuntos == 40);
        Assert.Contains(movimientos, m => m.VariacionPuntos == -20 && m.BeneficioFidelidadId == beneficio.Id);
        Assert.Contains(movimientos, m => m.VariacionPuntos == 20 && m.Motivo.Contains("error"));
        Assert.Contains(movimientos, m => m.VariacionPuntos == -15 && m.Motivo.Contains("duplicada"));
        var ficha = await new ConsultarFichaCliente.Handler(_clientes).HandleAsync(
            new ConsultarFichaCliente.Consulta(clienteId));
        Assert.Equal(25, ficha!.SaldoPuntos);
        Assert.Equal(4, ficha.MovimientosFidelidad.Count);
    }

    [Fact]
    public async Task AcumularConVariacionNoPositiva_Rechaza()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync();
        var resultado = await HandlerFidelidad().HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.ACUMULAR, 0, "Sin puntos", null, usuarioId, null));

        Assert.False(resultado.Exitoso);
        Assert.Equal(0, await _clientes.MovimientosFidelidadCliente.CountAsync());
    }

    private RegistrarMovimientoFidelidad.Handler HandlerFidelidad() =>
        new(_clientes, new AccesoPublicApi(_acceso));
}
