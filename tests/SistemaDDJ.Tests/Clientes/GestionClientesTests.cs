using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Clientes.Features.ActualizarCliente;
using SistemaDDJ.Web.Modules.Clientes.Features.BuscarClientes;
using SistemaDDJ.Web.Modules.Clientes.Features.CambiarEstadoCliente;
using SistemaDDJ.Web.Modules.Clientes.Features.ConsultarFichaCliente;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarCliente;

namespace SistemaDDJ.Tests.Clientes;

[Collection(ColeccionInventario.Nombre)]
public sealed class GestionClientesTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private SistemaDDJ.Web.Modules.Clientes.Data.ClientesDbContext _db = null!;

    public async Task InitializeAsync()
    {
        _db = bd.CrearContextoClientes();
        await bd.LimpiarAsync();
    }

    public Task DisposeAsync() => _db.DisposeAsync().AsTask();

    [Fact]
    public async Task RegistrarCliente_DatosValidos_CreaClienteActivoConUUIDv7()
    {
        var resultado = await new RegistrarCliente.Handler(_db).HandleAsync(
            new RegistrarCliente.Command("Ana", "Pérez", "ana@ejemplo.com", "0414-1234567"));

        Assert.True(resultado.Exitoso, string.Join(" ", resultado.Errores));
        var cliente = await _db.Clientes.SingleAsync();
        Assert.Equal(resultado.ClienteId, cliente.Id);
        Assert.Equal(7, cliente.Id.Version);
        Assert.Equal("Ana", cliente.Nombre);
        Assert.Equal("Pérez", cliente.Apellido);
        Assert.Equal("ana@ejemplo.com", cliente.Correo);
        Assert.Equal("0414-1234567", cliente.Telefono);
        Assert.True(cliente.Activo);
        Assert.NotEqual(default, cliente.CreadoEn);
    }

    [Theory]
    [InlineData("", "Apellido")]
    [InlineData("   ", "Apellido")]
    public async Task RegistrarCliente_SinNombre_RechazaYNoInserta(string nombre, string apellido)
    {
        var resultado = await new RegistrarCliente.Handler(_db).HandleAsync(
            new RegistrarCliente.Command(nombre, apellido, null, null));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("nombre", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, await _db.Clientes.CountAsync());
    }

    [Fact]
    public async Task RegistrarCliente_NombreExcedeLimite_RechazaYNoInserta()
    {
        var resultado = await new RegistrarCliente.Handler(_db).HandleAsync(
            new RegistrarCliente.Command(new string('A', 101), null, null, null));

        Assert.False(resultado.Exitoso);
        Assert.Equal(0, await _db.Clientes.CountAsync());
    }

    [Fact]
    public async Task ActualizarCliente_ModificaDatosSinCrearOtroRegistro()
    {
        var clienteId = await bd.CrearClienteAsync("Nombre original");
        var resultado = await new ActualizarCliente.Handler(_db).HandleAsync(
            new ActualizarCliente.Command(clienteId, "Nombre nuevo", "Apellido nuevo", "nuevo@correo.com", "0424-9998877"));

        Assert.True(resultado.Exitoso, string.Join(" ", resultado.Errores));
        Assert.Equal(1, await _db.Clientes.CountAsync());
        var cliente = await _db.Clientes.SingleAsync();
        Assert.Equal("Nombre nuevo", cliente.Nombre);
        Assert.Equal("Apellido nuevo", cliente.Apellido);
        Assert.Equal("nuevo@correo.com", cliente.Correo);
        Assert.Equal("0424-9998877", cliente.Telefono);
    }

    [Fact]
    public async Task ActualizarCliente_Inexistente_Rechaza()
    {
        var resultado = await new ActualizarCliente.Handler(_db).HandleAsync(
            new ActualizarCliente.Command(Guid.NewGuid(), "Nadie", null, null, null));

        Assert.False(resultado.Exitoso);
    }

    [Fact]
    public async Task CambiarEstadoCliente_BajaLogicaConservaFilaYPermiteReactivar()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente con historial");
        var ventaId = await CrearVentaInventarioAsync(usuarioId);
        _db.MovimientosCuentaCliente.Add(new MovimientoCuentaCliente
        {
            TipoMovimiento = TipoMovimientoCuenta.CARGO,
            Monto = 25m,
            OcurridoEn = DateTimeOffset.UtcNow,
            ClienteId = clienteId,
            MovimientoInventarioId = ventaId,
            RegistradoPorUsuarioId = usuarioId
        });
        await _db.SaveChangesAsync();

        var baja = await new CambiarEstadoCliente.Handler(_db).HandleAsync(
            new CambiarEstadoCliente.Command(clienteId, false));
        Assert.True(baja.Exitoso, string.Join(" ", baja.Errores));
        Assert.Equal(1, await _db.Clientes.CountAsync());
        Assert.False((await _db.Clientes.SingleAsync()).Activo);
        Assert.Equal(1, await _db.MovimientosCuentaCliente.CountAsync());

        var alta = await new CambiarEstadoCliente.Handler(_db).HandleAsync(
            new CambiarEstadoCliente.Command(clienteId, true));
        Assert.True(alta.Exitoso, string.Join(" ", alta.Errores));
        Assert.True((await _db.Clientes.SingleAsync()).Activo);
    }

    [Theory]
    [InlineData("ana", 1)]
    [InlineData("lópez", 1)]
    [InlineData("0414-555", 1)]
    [InlineData("ana@correo", 1)]
    [InlineData("Carlos", 1)]
    [InlineData("noexiste", 0)]
    public async Task BuscarClientes_PorNombreApellidoTelefonoOCorreo(string termino, int esperados)
    {
        var anaId = await bd.CrearClienteAsync("Ana");
        await using (var db = bd.CrearContextoClientes())
        {
            var ana = await db.Clientes.SingleAsync(c => c.Id == anaId);
            ana.Apellido = "García";
            ana.Correo = "ana@correo.com";
            ana.Telefono = "0424-1112233";
            db.Clientes.Add(new Cliente
            {
                Nombre = "Carlos", Apellido = "López", Correo = "carlos@correo.com",
                Telefono = "0414-5551234", CreadoEn = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var resultados = await new BuscarClientes.Handler(_db).HandleAsync(
            new BuscarClientes.Consulta(termino, SoloActivos: true));

        Assert.Equal(esperados, resultados.Count);
    }

    [Fact]
    public async Task BuscarClientes_SoloActivos_ExcluyeBajaLogica()
    {
        var clienteId = await bd.CrearClienteAsync("Visible");
        await bd.CrearClienteAsync("Oculta");
        await using (var db = bd.CrearContextoClientes())
        {
            var oculta = await db.Clientes.SingleAsync(c => c.Nombre == "Oculta");
            oculta.Activo = false;
            await db.SaveChangesAsync();
        }
        _ = clienteId;

        var activos = await new BuscarClientes.Handler(_db).HandleAsync(new BuscarClientes.Consulta(null, true));
        var todos = await new BuscarClientes.Handler(_db).HandleAsync(new BuscarClientes.Consulta(null, false));

        Assert.Single(activos);
        Assert.Equal("Visible", activos[0].Nombre);
        Assert.Equal(2, todos.Count);
    }

    [Fact]
    public async Task ConsultarFichaCliente_CalculaSaldoDeudorYPuntosDesdeMovimientos()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Ficha integral");
        var beneficioId = await CrearBeneficioAsync("Descuento", 20);
        var ventaId = await CrearVentaInventarioAsync(usuarioId);
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuarioId);
        await RegistrarCuentaAsync(clienteId, TipoMovimientoCuenta.CARGO, 100m, usuarioId,
            movimientoInventarioId: ventaId);
        await RegistrarCuentaAsync(clienteId, TipoMovimientoCuenta.PAGO, 40m, usuarioId, metodoPago: "Efectivo");
        await RegistrarCuentaAsync(clienteId, TipoMovimientoCuenta.CARGO, 50m, usuarioId,
            ordenServicioId: ordenId);
        await RegistrarPuntosAsync(clienteId, 30, "Compra", usuarioId);
        await RegistrarPuntosAsync(clienteId, -20, "Canje", usuarioId, beneficioId);

        var ficha = await new ConsultarFichaCliente.Handler(_db).HandleAsync(
            new ConsultarFichaCliente.Consulta(clienteId));

        Assert.NotNull(ficha);
        Assert.Equal(110m, ficha.SaldoPendiente);
        Assert.Equal(10, ficha.SaldoPuntos);
        Assert.Equal(3, ficha.MovimientosCuenta.Count);
        Assert.Equal(2, ficha.MovimientosFidelidad.Count);
        Assert.Contains(ficha.MovimientosFidelidad, m => m.NombreBeneficio == "Descuento");
    }

    [Fact]
    public async Task ConsultarFichaCliente_Inexistente_RetornaNull()
    {
        var ficha = await new ConsultarFichaCliente.Handler(_db).HandleAsync(
            new ConsultarFichaCliente.Consulta(Guid.NewGuid()));

        Assert.Null(ficha);
    }

    private async Task<Guid> CrearVentaInventarioAsync(int usuarioId)
    {
        await using var inventario = bd.CrearContexto();
        var movimiento = new SistemaDDJ.Web.Modules.Inventario.Entities.MovimientoInventario
        {
            TipoMovimiento = SistemaDDJ.Web.Modules.Inventario.Entities.TipoMovimientoInventario.SALIDA,
            Motivo = SistemaDDJ.Web.Modules.Inventario.Entities.MotivoMovimientoInventario.VENTA,
            OcurridoEn = DateTimeOffset.UtcNow,
            RegistradoPorUsuarioId = usuarioId
        };
        inventario.MovimientosInventario.Add(movimiento);
        await inventario.SaveChangesAsync();
        return movimiento.Id;
    }

    private async Task<int> CrearBeneficioAsync(string nombre, int costo)
    {
        var beneficio = new BeneficioFidelidad { Nombre = nombre, CostoPuntos = costo };
        _db.BeneficiosFidelidad.Add(beneficio);
        await _db.SaveChangesAsync();
        return beneficio.Id;
    }

    private async Task RegistrarCuentaAsync(
        Guid clienteId, TipoMovimientoCuenta tipo, decimal monto, int usuarioId,
        Guid? ordenServicioId = null, Guid? movimientoInventarioId = null, string? metodoPago = null)
    {
        _db.MovimientosCuentaCliente.Add(new MovimientoCuentaCliente
        {
            TipoMovimiento = tipo, Monto = monto, OcurridoEn = DateTimeOffset.UtcNow,
            ClienteId = clienteId, OrdenServicioId = ordenServicioId,
            MovimientoInventarioId = movimientoInventarioId,
            MetodoPago = metodoPago, RegistradoPorUsuarioId = usuarioId
        });
        await _db.SaveChangesAsync();
    }

    private async Task RegistrarPuntosAsync(
        Guid clienteId, int variacion, string motivo, int usuarioId, int? beneficioId = null)
    {
        _db.MovimientosFidelidadCliente.Add(new MovimientoFidelidadCliente
        {
            VariacionPuntos = variacion, Motivo = motivo, OcurridoEn = DateTimeOffset.UtcNow,
            ClienteId = clienteId, BeneficioFidelidadId = beneficioId, RegistradoPorUsuarioId = usuarioId
        });
        await _db.SaveChangesAsync();
    }
}
