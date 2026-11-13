using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Acceso.Features;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Clientes.Features;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;
using SistemaDDJ.Web.Modules.Inventario.Features;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CancelarOrdenServicio;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CrearOrdenServicio;

namespace SistemaDDJ.Tests.Personalizacion;

[Collection(ColeccionPersonalizacion.Nombre)]
public sealed class CancelacionOrdenTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private PersonalizacionDbContext _db = null!;
    private InventarioDbContext _inventario = null!;
    private ClientesDbContext _clientes = null!;
    private CrearOrdenServicio.Handler _crear = null!;
    private CancelarOrdenServicio.Handler _cancelar = null!;
    private int _usuarioId;
    private Guid _clienteId;
    private int _tecnicaId;
    private int _insumoId;

    public async Task InitializeAsync()
    {
        await bd.LimpiarAsync();
        _db = bd.CrearContextoPersonalizacion();
        _inventario = bd.CrearContexto();
        _clientes = bd.CrearContextoClientes();
        var clientesApi = new ClientesPublicApi(_clientes);
        _crear = new CrearOrdenServicio.Handler(
            _db,
            new AccesoPublicApi(bd.CrearContextoAcceso()),
            clientesApi,
            new InventarioPublicApi(_inventario));
        _cancelar = new CancelarOrdenServicio.Handler(
            _db,
            new AccesoPublicApi(bd.CrearContextoAcceso()),
            new InventarioPublicApi(_inventario),
            clientesApi);

        _usuarioId = await bd.CrearUsuarioAsync();
        _clienteId = await bd.CrearClienteAsync("Cliente cancelación");
        _tecnicaId = await CrearTecnicaAsync();
        _insumoId = await CrearInsumoAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _inventario.DisposeAsync();
        await _clientes.DisposeAsync();
    }

    [Fact]
    public async Task CancelarOrden_ConConsumoDeInsumos_AdvierteNoRevierteStockYDejaDeudaCero()
    {
        var creada = await _crear.HandleAsync(Comando());
        var consumo = await RegistrarConsumoAsync(creada.OrdenId!.Value);

        var resultado = await _cancelar.HandleAsync(
            new CancelarOrdenServicio.Command(creada.OrdenId.Value, _usuarioId, null, "Cliente desistió"));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        Assert.NotEmpty(resultado.Advertencias);
        Assert.Contains(resultado.Advertencias, a => a.Contains("consumo") || a.Contains("insumos"));

        await using var inventario = bd.CrearContexto();
        Assert.Equal(1, await inventario.MovimientosInventario.CountAsync(m => m.Id == consumo));

        await using var cuentas = bd.CrearContextoClientes();
        var cargo = await cuentas.MovimientosCuentaCliente.SingleAsync(m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO);
        Assert.Equal(50m, cargo.Monto);
        var totalPagado = await cuentas.MovimientosCuentaCliente
            .Where(m => m.TipoMovimiento == TipoMovimientoCuenta.PAGO)
            .SumAsync(m => m.Monto);
        Assert.Equal(cargo.Monto, totalPagado);

        await using var ordenes = bd.CrearContextoPersonalizacion();
        Assert.Equal(EstadoOrdenServicio.CANCELADO, (await ordenes.OrdenesServicio.SingleAsync()).Estado);
    }

    [Fact]
    public async Task CancelarOrden_SinConsumo_ConRetencionParcial_ActualizaCargoAlMontoRetenido()
    {
        var creada = await _crear.HandleAsync(Comando());

        var resultado = await _cancelar.HandleAsync(
            new CancelarOrdenServicio.Command(creada.OrdenId!.Value, _usuarioId, 20m, "Cancelación anticipada"));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        Assert.Empty(resultado.Advertencias);
        await using var cuentas = bd.CrearContextoClientes();
        var cargo = await cuentas.MovimientosCuentaCliente.SingleAsync(m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO);
        Assert.Equal(20m, cargo.Monto);
    }

    [Fact]
    public async Task CancelarOrden_SinConsumo_AnulandoCargoTotalmente_EliminaCargoYDejaAbonoAFavor()
    {
        var creada = await _crear.HandleAsync(Comando());

        var resultado = await _cancelar.HandleAsync(
            new CancelarOrdenServicio.Command(creada.OrdenId!.Value, _usuarioId, 0m, "Cliente desistió antes de iniciar"));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        await using var cuentas = bd.CrearContextoClientes();
        Assert.False(await cuentas.MovimientosCuentaCliente.AnyAsync(m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO));
        var pagos = await cuentas.MovimientosCuentaCliente
            .Where(m => m.TipoMovimiento == TipoMovimientoCuenta.PAGO)
            .SumAsync(m => m.Monto);
        Assert.Equal(50m, pagos);
    }

    [Fact]
    public async Task CancelarOrden_ConRetencionMayorAlPagoInicial_EsRechazada()
    {
        var creada = await _crear.HandleAsync(Comando());

        var resultado = await _cancelar.HandleAsync(
            new CancelarOrdenServicio.Command(creada.OrdenId!.Value, _usuarioId, 80m, "Monto inválido"));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("retenido"));
    }

    [Fact]
    public async Task CancelarOrden_YaEntregadaOCancelada_EsRechazada()
    {
        var creada = await _crear.HandleAsync(Comando());
        await using (var db = bd.CrearContextoPersonalizacion())
        {
            var orden = await db.OrdenesServicio.SingleAsync();
            orden.Estado = EstadoOrdenServicio.ENTREGADO;
            await db.SaveChangesAsync();
        }

        var resultado = await new CancelarOrdenServicio.Handler(
                bd.CrearContextoPersonalizacion(),
                new AccesoPublicApi(bd.CrearContextoAcceso()),
                new InventarioPublicApi(_inventario),
                new ClientesPublicApi(_clientes))
            .HandleAsync(new CancelarOrdenServicio.Command(creada.OrdenId!.Value, _usuarioId, 0m, "Tarde"));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("estado"));
    }

    private CrearOrdenServicio.Command Comando() => new(
        ClienteId: _clienteId,
        CreadoPorUsuarioId: _usuarioId,
        AsignadoAUsuarioId: null,
        SolicitadoEn: null,
        VenceEn: DateTimeOffset.UtcNow.AddDays(5),
        Notas: null,
        PagoInicial: 50m,
        MetodoPago: "efectivo",
        ReferenciaPago: null,
        Lineas: [new CrearOrdenServicio.Linea("Estampado", 1, 100m, _insumoId, [_tecnicaId], null)]);

    private async Task<Guid> RegistrarConsumoAsync(Guid ordenId)
    {
        var movimiento = new MovimientoInventario
        {
            TipoMovimiento = TipoMovimientoInventario.SALIDA,
            Motivo = MotivoMovimientoInventario.CONSUMO,
            OcurridoEn = DateTimeOffset.UtcNow,
            OrdenServicioId = ordenId,
            RegistradoPorUsuarioId = _usuarioId,
            Detalles = [new DetalleMovimientoInventario { ArticuloId = _insumoId, Cantidad = 1m, CostoUnitario = 1.20m }]
        };
        _inventario.MovimientosInventario.Add(movimiento);
        await _inventario.SaveChangesAsync();
        return movimiento.Id;
    }

    private async Task<int> CrearTecnicaAsync()
    {
        await using var db = bd.CrearContextoPersonalizacion();
        var tecnica = new TecnicaPersonalizacion { Nombre = "DTF" };
        db.TecnicasPersonalizacion.Add(tecnica);
        await db.SaveChangesAsync();
        return tecnica.Id;
    }

    private async Task<int> CrearInsumoAsync()
    {
        await using var db = bd.CrearContexto();
        var categoria = new CategoriaArticulo { Nombre = "Insumos de corte" };
        db.CategoriasArticulo.Add(categoria);
        await db.SaveChangesAsync();
        var articulo = new Articulo
        {
            Codigo = "INS-200",
            Nombre = "Vinil textil",
            Unidad = UnidadMedida.METRO,
            Tipo = ArticuloTipo.INSUMO,
            CostoUnitario = 3.50m,
            CategoriaId = categoria.Id
        };
        db.Articulos.Add(articulo);
        await db.SaveChangesAsync();
        db.Insumos.Add(new Insumo { ArticuloId = articulo.Id, Descripcion = articulo.Nombre });
        await db.SaveChangesAsync();
        return articulo.Id;
    }
}
