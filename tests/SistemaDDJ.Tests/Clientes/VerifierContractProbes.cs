using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Modules.Acceso.Data;
using SistemaDDJ.Web.Modules.Acceso.Features;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Clientes.Features;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarMovimientoCuenta;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarMovimientoFidelidad;
using SistemaDDJ.Web.Modules.Clientes.PublicApi;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;
using SistemaDDJ.Web.Modules.Inventario.Features;
using SistemaDDJ.Web.Modules.Inventario.Features.ConsultarStock;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarVentaProductos;
using SistemaDDJ.Web.Modules.Inventario.PublicApi;
using SistemaDDJ.Web.Modules.Personalizacion.Features;
using SistemaDDJ.Web.Modules.Personalizacion.PublicApi;

namespace SistemaDDJ.Tests.Clientes;

[Collection(ColeccionInventario.Nombre)]
public sealed class VerifierContractProbes(BaseDatosPruebaInventario bd) : IAsyncLifetime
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
    public Task DisposeAsync() => Task.CompletedTask;

    private IClientesPublicApi ApiClientes() => new ClientesPublicApi(_clientes);
    private IInventarioPublicApi ApiInventario() => new InventarioPublicApi(_inventario);
    private IPersonalizacionPublicApi ApiPersonalizacion() =>
        new PersonalizacionPublicApi(bd.CrearContextoPersonalizacion());

    private async Task<int> CrearProductoAsync(decimal precio, decimal stock)
    {
        var cat = new CategoriaArticulo { Nombre = $"Cat {Guid.NewGuid():N}"[..18], Tipo = ArticuloTipo.PRODUCTO };
        _inventario.CategoriasArticulo.Add(cat);
        await _inventario.SaveChangesAsync();
        var articulo = new Articulo
        {
            Codigo = $"ART-{Guid.NewGuid():N}"[..12], Nombre = "Producto sonda",
            Unidad = UnidadMedida.UNIDAD, CostoUnitario = 5m, CategoriaId = cat.Id
        };
        _inventario.Articulos.Add(articulo);
        await _inventario.SaveChangesAsync();
        _inventario.Productos.Add(new Producto { ArticuloId = articulo.Id, Sku = $"SKU-{Guid.NewGuid():N}"[..12], PrecioVenta = precio });
        _inventario.MovimientosInventario.Add(new MovimientoInventario
        {
            TipoMovimiento = TipoMovimientoInventario.ENTRADA, Motivo = MotivoMovimientoInventario.AJUSTE,
            OcurridoEn = DateTimeOffset.UtcNow, Notas = "Stock inicial",
            RegistradoPorUsuarioId = await _acceso.Usuarios.Select(u => u.Id).FirstAsync(),
            Detalles = [new DetalleMovimientoInventario { ArticuloId = articulo.Id, Cantidad = stock }]
        });
        await _inventario.SaveChangesAsync();
        return articulo.Id;
    }

    private sealed class CargoFallidoApi(IClientesPublicApi real) : IClientesPublicApi
    {
        public IDbContextTransaction? UltimaTransaccion { get; private set; }
        public Task<ClienteResumenDto?> ObtenerActivoAsync(Guid id, CancellationToken ct = default) =>
            real.ObtenerActivoAsync(id, ct);
        public Task<ResultadoRegistroClienteDto> RegistrarClienteAsync(
            string nombre, string? apellido, string? correo, string? telefono, CancellationToken ct = default) =>
            real.RegistrarClienteAsync(nombre, apellido, correo, telefono, ct);
        public Task<IReadOnlyList<ClienteResumenDto>> ListarActivosAsync(CancellationToken ct = default) =>
            real.ListarActivosAsync(ct);
        public Task<EstadoCuentaOrdenDto> ObtenerEstadoCuentaOrdenAsync(
            Guid id, string? numeroOrden = null, CancellationToken ct = default) =>
            real.ObtenerEstadoCuentaOrdenAsync(id, numeroOrden, ct);
        public Task<ResultadoCuentaDto> RegistrarCargoYPagoInicialOrdenAsync(
            Guid clienteId, Guid ordenServicioId, decimal total, decimal inicial, string metodo,
            string? referencia, int usuarioId, string? numeroOrden = null, CancellationToken ct = default) =>
            real.RegistrarCargoYPagoInicialOrdenAsync(clienteId, ordenServicioId, total, inicial,
                metodo, referencia, usuarioId, numeroOrden, ct);
        public Task<ResultadoCuentaDto> AjustarCargoOrdenAsync(Guid id, decimal monto, string notas, CancellationToken ct = default) =>
            real.AjustarCargoOrdenAsync(id, monto, notas, ct);
        public Task<ResultadoCuentaDto> RegistrarCargoVentaCreditoAsync(
            Guid clienteId, Guid movimientoInventarioId, decimal monto, int usuarioId,
            IDbContextTransaction? transaccion = null, CancellationToken ct = default)
        {
            UltimaTransaccion = transaccion;
            return Task.FromResult(new ResultadoCuentaDto(["Fallo simulado de cargo"]));
        }
    }

    // S2: adición de IClientesPublicApi sin transacción + validaciones de entrada.
    [Fact]
    public async Task RegistrarCargoVentaCreditoAsync_SinTransaccion_ValidaYRegistra()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Sonda cargo");
        var inactivoId = await bd.CrearClienteAsync("Sonda inactiva");
        _clientes.Clientes.Single(c => c.Id == inactivoId).Activo = false;
        await _clientes.SaveChangesAsync();
        var productoId = await CrearProductoAsync(10m, 5m);

        var venta = await new RegistrarVentaProductos.Handler(
            _inventario, new AccesoPublicApi(_acceso), ApiClientes()).HandleAsync(
            new RegistrarVentaProductos.Command(
                usuarioId, clienteId, false, "VTA-SONDA", null,
                [new RegistrarVentaProductos.Linea(productoId, 2)]));
        Assert.True(venta.Exitoso, string.Join(" ", venta.Errores));

        var api = ApiClientes();
        var cargo = await api.RegistrarCargoVentaCreditoAsync(clienteId, venta.MovimientoId!.Value, 20m, usuarioId);
        Assert.True(cargo.Exitoso, string.Join(" ", cargo.Errores));
        var fila = await _clientes.MovimientosCuentaCliente.SingleAsync();
        Assert.Equal(TipoMovimientoCuenta.CARGO, fila.TipoMovimiento);
        Assert.Equal(20m, fila.Monto);
        Assert.Equal(venta.MovimientoId, fila.MovimientoInventarioId);
        Assert.Null(fila.OrdenServicioId);
        Assert.Null(fila.MetodoPago);

        var antes = await _clientes.MovimientosCuentaCliente.CountAsync();
        Assert.Equal(["El monto del cargo debe ser mayor que 0."],
            (await api.RegistrarCargoVentaCreditoAsync(clienteId, venta.MovimientoId.Value, 0m, usuarioId)).Errores);
        Assert.Contains("La venta que origina el cargo es obligatoria.",
            (await api.RegistrarCargoVentaCreditoAsync(clienteId, Guid.Empty, 10m, usuarioId)).Errores);
        Assert.Equal(["El cliente no existe o está inactivo."],
            (await api.RegistrarCargoVentaCreditoAsync(inactivoId, venta.MovimientoId.Value, 10m, usuarioId)).Errores);
        Assert.Equal(antes, await _clientes.MovimientosCuentaCliente.CountAsync());
    }

    // S2: si el CARGO falla, la venta y el stock se revierten y se comparte la transacción del llamador.
    [Fact]
    public async Task RegistrarVentaProductos_CargoFallido_RevierteVentaYStock()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Sonda rollback");
        var productoId = await CrearProductoAsync(12m, 10m);
        var stub = new CargoFallidoApi(ApiClientes());

        var resultado = await new RegistrarVentaProductos.Handler(
            _inventario, new AccesoPublicApi(_acceso), stub).HandleAsync(
            new RegistrarVentaProductos.Command(
                usuarioId, clienteId, true, "VTA-ROLLBACK", null,
                [new RegistrarVentaProductos.Linea(productoId, 3)]));

        Assert.False(resultado.Exitoso);
        Assert.Null(resultado.MovimientoId);
        Assert.Equal(["Fallo simulado de cargo"], resultado.Errores);
        Assert.NotNull(stub.UltimaTransaccion?.GetDbTransaction());
        Assert.Equal(0, await _inventario.MovimientosInventario.CountAsync(m => m.Motivo == MotivoMovimientoInventario.VENTA));
        Assert.Equal(0, await _clientes.MovimientosCuentaCliente.CountAsync());
        Assert.Equal(10m, (await SaldosInventario.ObtenerSaldosAsync(_inventario))[productoId]);
    }

    // S1: métodos de solo lectura aditivos filtran por cliente y totalizan compras.
    [Fact]
    public async Task LecturasAditivas_FichaFiltraPorClienteYTotaliza()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var c1 = await bd.CrearClienteAsync("Sonda A");
        var c2 = await bd.CrearClienteAsync("Sonda B");
        var vacio = await bd.CrearClienteAsync("Sonda vacía");
        var p1 = await CrearProductoAsync(7m, 10m);
        var p2 = await CrearProductoAsync(11m, 10m);
        var venta = new RegistrarVentaProductos.Handler(
            _inventario, new AccesoPublicApi(_acceso), ApiClientes());

        var v1 = await venta.HandleAsync(new RegistrarVentaProductos.Command(
            usuarioId, c1, false, "VTA-A1", null, [new RegistrarVentaProductos.Linea(p1, 2)]));
        var v2 = await venta.HandleAsync(new RegistrarVentaProductos.Command(
            usuarioId, c1, false, "VTA-A2", null, [new RegistrarVentaProductos.Linea(p2, 1)]));
        _ = await venta.HandleAsync(new RegistrarVentaProductos.Command(
            usuarioId, c2, false, "VTA-B1", null, [new RegistrarVentaProductos.Linea(p1, 1)]));
        Assert.True(v1.Exitoso && v2.Exitoso);
        var o1 = await bd.CrearOrdenServicioAsync(c1, usuarioId, totalCotizado: 100m);
        _ = await bd.CrearOrdenServicioAsync(c2, usuarioId, totalCotizado: 50m);

        var ventasA = await ApiInventario().ListarVentasPorClienteAsync(c1);
        Assert.Equal(2, ventasA.Count);
        Assert.Contains(ventasA, v => v.MovimientoId == v1.MovimientoId && v.Total == 14m && v.Referencia == "VTA-A1");
        Assert.Contains(ventasA, v => v.MovimientoId == v2.MovimientoId && v.Total == 11m && v.Referencia == "VTA-A2");
        Assert.Single(await ApiInventario().ListarVentasPorClienteAsync(c2));
        Assert.Empty(await ApiInventario().ListarVentasPorClienteAsync(vacio));

        Assert.Equal(o1, Assert.Single(await ApiPersonalizacion().ListarPorClienteAsync(c1)).Id);
        Assert.Single(await ApiPersonalizacion().ListarPorClienteAsync(c2));
        Assert.Empty(await ApiPersonalizacion().ListarPorClienteAsync(vacio));
    }

    // S2-S5: ningún comando rechazado muta el estado persistido.
    [Fact]
    public async Task ComandosRechazados_NoMutanDatosPersistidos()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Sonda invariante");
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuarioId, totalCotizado: 100m);
        var productoId = await CrearProductoAsync(10m, 5m);
        var beneficio = new BeneficioFidelidad { Nombre = "Beneficio invariante", CostoPuntos = 20 };
        _clientes.BeneficiosFidelidad.Add(beneficio);
        await _clientes.SaveChangesAsync();

        var cuenta = new RegistrarMovimientoCuenta.Handler(_clientes, new AccesoPublicApi(_acceso));
        var puntos = new RegistrarMovimientoFidelidad.Handler(_clientes, new AccesoPublicApi(_acceso));
        Assert.True((await cuenta.HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.CARGO, 100m, null, null, null, null, ordenId, null, usuarioId))).Exitoso);
        Assert.True((await puntos.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.ACUMULAR, 10, "Compra", null, usuarioId, null))).Exitoso);

        var antes = await HashTablasAsync();
        Assert.False((await cuenta.HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.CARGO, 0m, null, null, null, null, ordenId, null, usuarioId))).Exitoso);
        Assert.False((await cuenta.HandleAsync(new RegistrarMovimientoCuenta.Command(
            clienteId, TipoMovimientoCuenta.PAGO, 101m, "Efectivo", null, null, null, null, null, usuarioId))).Exitoso);
        Assert.False((await puntos.HandleAsync(new RegistrarMovimientoFidelidad.Command(
            clienteId, OperacionFidelidad.CANJEAR, 0, "Canje", beneficio.Id, usuarioId, null))).Exitoso);
        Assert.False((await ApiClientes().RegistrarCargoVentaCreditoAsync(clienteId, Guid.NewGuid(), -1m, usuarioId)).Exitoso);
        Assert.Equal(antes, await HashTablasAsync());
    }

    // S1 (ficha): el detalle de productos de una venta se expone por la API pública de Inventario.
    [Fact]
    public async Task ListarProductosVentaAsync_DevuelveLineasYCodigosDeLaVenta()
    {
        var usuarioId = await bd.CrearUsuarioAsync();
        var clienteId = await bd.CrearClienteAsync("Sonda líneas");
        var productoId = await CrearProductoAsync(12m, 5m);
        var venta = await new RegistrarVentaProductos.Handler(
            _inventario, new AccesoPublicApi(_acceso), ApiClientes()).HandleAsync(
            new RegistrarVentaProductos.Command(
                usuarioId, clienteId, false, "VTA-LINEAS", null,
                [new RegistrarVentaProductos.Linea(productoId, 3)]));
        Assert.True(venta.Exitoso, string.Join(" ", venta.Errores));

        var lineas = await ApiInventario().ListarProductosVentaAsync(venta.MovimientoId!.Value);
        var linea = Assert.Single(lineas);
        Assert.Equal("Producto sonda", linea.Articulo);
        Assert.Equal(3m, linea.Cantidad);
        Assert.Equal(12m, linea.PrecioUnitario);
        Assert.Equal(36m, linea.Subtotal);
        Assert.StartsWith("SKU-", linea.Sku);
        Assert.Empty(await ApiInventario().ListarProductosVentaAsync(Guid.NewGuid()));
    }

    private async Task<string> HashTablasAsync()
    {
        await using var db = bd.CrearContexto();
        var sql = @"
            SELECT md5(string_agg(
                coalesce((SELECT count(*) || ':' || coalesce(string_agg(m.id::text || m.tipo_movimiento || m.monto::text, ',' ORDER BY m.id), '') FROM clientes.movimiento_cuenta_cliente m), '') ||
                coalesce((SELECT count(*) || ':' || coalesce(string_agg(f.id::text || f.variacion_puntos::text, ',' ORDER BY f.id), '') FROM clientes.movimiento_fidelidad_cliente f), '') ||
                coalesce((SELECT count(*) || ':' || coalesce(string_agg(i.id::text || i.motivo::text, ',' ORDER BY i.id), '') FROM inventario.movimiento_inventario i), ''), '')) AS value";
        await using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = sql;
        if (cmd.Connection!.State != System.Data.ConnectionState.Open) await cmd.Connection.OpenAsync();
        return (await cmd.ExecuteScalarAsync())?.ToString() ?? string.Empty;
    }
}
