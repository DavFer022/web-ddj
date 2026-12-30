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
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarVentaProductos;

namespace SistemaDDJ.Tests.Clientes;

[Collection(ColeccionInventario.Nombre)]
public sealed class CuentaClienteTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private ClientesDbContext _clientes = null!;
    private InventarioDbContext _inventario = null!;
    private AccesoDbContext _acceso = null!;

    public async Task InitializeAsync()
    {
        _clientes = bd.CrearContextoClientes();
        _inventario = bd.CrearContexto();
        _acceso = bd.CrearContextoAcceso();
        await bd.LimpiarAsync();
    }

    public async Task DisposeAsync()
    {
        await _clientes.DisposeAsync();
        await _inventario.DisposeAsync();
        await _acceso.DisposeAsync();
    }

    [Fact]
    public async Task VentaACredito_CreaCargoUnicoPorElTotalYDejaSaldoPendiente()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente crédito");
        var productoId = await CrearProductoAsync(12m, 10m);

        var resultado = await CrearVentaHandler().HandleAsync(new RegistrarVentaProductos.Command(
            usuarioId, clienteId, EsCredito: true, "VTA-CRED-1", null,
            [new RegistrarVentaProductos.Linea(productoId, 3)]));

        Assert.True(resultado.Exitoso, string.Join(" ", resultado.Errores));
        var cargo = await _clientes.MovimientosCuentaCliente.SingleAsync();
        Assert.Equal(TipoMovimientoCuenta.CARGO, cargo.TipoMovimiento);
        Assert.Equal(36m, cargo.Monto);
        Assert.Equal(clienteId, cargo.ClienteId);
        Assert.Equal(resultado.MovimientoId, cargo.MovimientoInventarioId);
        Assert.Null(cargo.OrdenServicioId);
        Assert.Null(cargo.MetodoPago);

        var ficha = await new ConsultarFichaCliente.Handler(_clientes).HandleAsync(
            new ConsultarFichaCliente.Consulta(clienteId));
        Assert.Equal(36m, ficha!.SaldoPendiente);
    }

    [Fact]
    public async Task VentaDeContadoConCliente_NoCreaCargo()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Cliente contado");
        var productoId = await CrearProductoAsync(12m, 10m);

        var resultado = await CrearVentaHandler().HandleAsync(new RegistrarVentaProductos.Command(
            usuarioId, clienteId, EsCredito: false, "VTA-CONT-1", null,
            [new RegistrarVentaProductos.Linea(productoId, 1)]));

        Assert.True(resultado.Exitoso, string.Join(" ", resultado.Errores));
        Assert.Equal(0, await _clientes.MovimientosCuentaCliente.CountAsync());
    }

    [Fact]
    public async Task RegistrarMovimientoCuenta_CargoConAmbasReferencias_Rechaza()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync();
        var resultado = await HandlerCuenta().HandleAsync(Cargo(clienteId, usuarioId,
            ordenServicioId: Guid.NewGuid(), movimientoInventarioId: Guid.NewGuid()));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("referencia", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, await _clientes.MovimientosCuentaCliente.CountAsync());
    }

    [Fact]
    public async Task RegistrarMovimientoCuenta_CargoSinReferencia_Rechaza()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync();
        var resultado = await HandlerCuenta().HandleAsync(Cargo(clienteId, usuarioId));

        Assert.False(resultado.Exitoso);
        Assert.Equal(0, await _clientes.MovimientosCuentaCliente.CountAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task RegistrarMovimientoCuenta_MontoNoPositivo_Rechaza(decimal monto)
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync();
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuarioId);

        var resultado = await HandlerCuenta().HandleAsync(
            new RegistrarMovimientoCuenta.Command(
                clienteId, TipoMovimientoCuenta.CARGO, monto, null, null, null, null,
                ordenId, null, usuarioId));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("mayor que 0", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, await _clientes.MovimientosCuentaCliente.CountAsync());
    }

    [Fact]
    public async Task RegistrarMovimientoCuenta_PagoConReferenciaOMetodoFaltante_Rechaza()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync();
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuarioId);

        var conReferencia = await HandlerCuenta().HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.PAGO, 10m, "Efectivo", null, null, null,
            ordenId, null, usuarioId));
        Assert.False(conReferencia.Exitoso);

        var sinMetodo = await HandlerCuenta().HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.PAGO, 10m, null, null, null, null,
            null, null, usuarioId));
        Assert.False(sinMetodo.Exitoso);
        Assert.Contains(sinMetodo.Errores, e => e.Contains("método de pago", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, await _clientes.MovimientosCuentaCliente.CountAsync());
    }

    [Fact]
    public async Task RegistrarMovimientoCuenta_CargoDuplicatePorOrden_Rechaza()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync();
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuarioId);

        var primero = await HandlerCuenta().HandleAsync(Cargo(clienteId, usuarioId, ordenServicioId: ordenId, monto: 100m));
        Assert.True(primero.Exitoso, string.Join(" ", primero.Errores));

        var segundo = await HandlerCuenta().HandleAsync(Cargo(clienteId, usuarioId, ordenServicioId: ordenId, monto: 100m));
        Assert.False(segundo.Exitoso);
        Assert.Equal(1, await _clientes.MovimientosCuentaCliente.CountAsync());
    }

    [Fact]
    public async Task RegistrarMovimientoCuenta_CargoYPago_CalculaSaldoDinamicamente()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync();
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuarioId);

        Assert.True((await HandlerCuenta().HandleAsync(
            Cargo(clienteId, usuarioId, ordenServicioId: ordenId, monto: 100m))).Exitoso);
        Assert.True((await HandlerCuenta().HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.PAGO, 60m, "Transferencia", "TRF-001", null, null,
            null, null, usuarioId))).Exitoso);

        var ficha = await new ConsultarFichaCliente.Handler(_clientes).HandleAsync(
            new ConsultarFichaCliente.Consulta(clienteId));
        Assert.Equal(40m, ficha!.SaldoPendiente);
        Assert.Equal(2, ficha.MovimientosCuenta.Count);
    }

    private RegistrarMovimientoCuenta.Handler HandlerCuenta() => new(_clientes, new AccesoPublicApi(_acceso));

    private RegistrarVentaProductos.Handler CrearVentaHandler() => new(
        _inventario, new AccesoPublicApi(_acceso), new ClientesPublicApi(_clientes));

    private static RegistrarMovimientoCuenta.Command Cargo(
        Guid clienteId, int usuarioId, decimal monto = 50m,
        Guid? ordenServicioId = null, Guid? movimientoInventarioId = null) =>
        new(clienteId, TipoMovimientoCuenta.CARGO, monto, null, null, null, null,
            ordenServicioId, movimientoInventarioId, usuarioId);

    private async Task<int> CrearProductoAsync(decimal precio, decimal stock)
    {
        var categoria = new CategoriaArticulo { Nombre = $"Productos {Guid.NewGuid():N}"[..20], Tipo = ArticuloTipo.PRODUCTO };
        _inventario.CategoriasArticulo.Add(categoria);
        await _inventario.SaveChangesAsync();
        var articulo = new Articulo
        {
            Codigo = $"P-{Guid.NewGuid():N}"[..12],
            Nombre = "Producto de prueba",
            Unidad = UnidadMedida.UNIDAD,
            CostoUnitario = 5m,
            CategoriaId = categoria.Id
        };
        _inventario.Articulos.Add(articulo);
        await _inventario.SaveChangesAsync();
        _inventario.Productos.Add(new Producto { ArticuloId = articulo.Id, Sku = $"SKU-{Guid.NewGuid():N}"[..12], PrecioVenta = precio });
        _inventario.MovimientosInventario.Add(new MovimientoInventario
        {
            TipoMovimiento = TipoMovimientoInventario.ENTRADA,
            Motivo = MotivoMovimientoInventario.AJUSTE,
            OcurridoEn = DateTimeOffset.UtcNow,
            Notas = "Stock inicial",
            RegistradoPorUsuarioId = await _acceso.Usuarios.Select(u => u.Id).FirstAsync(),
            Detalles = [new DetalleMovimientoInventario { ArticuloId = articulo.Id, Cantidad = stock }]
        });
        await _inventario.SaveChangesAsync();
        return articulo.Id;
    }
}
