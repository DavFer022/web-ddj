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
using SistemaDDJ.Web.Modules.Personalizacion.Features.CambiarEstadoOrdenServicio;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ConsultarTrazabilidadInsumosOrden;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CrearOrdenServicio;

namespace SistemaDDJ.Tests.Personalizacion;

[Collection(ColeccionPersonalizacion.Nombre)]
public sealed class PrendaClienteYConsumosTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private PersonalizacionDbContext _db = null!;
    private InventarioDbContext _inventario = null!;
    private CrearOrdenServicio.Handler _crear = null!;
    private CambiarEstadoOrdenServicio.Handler _cambiarEstado = null!;
    private int _usuarioId;
    private Guid _clienteId;
    private int _tecnicaId;
    private int _insumoId;

    public async Task InitializeAsync()
    {
        await bd.LimpiarAsync();
        _db = bd.CrearContextoPersonalizacion();
        _inventario = bd.CrearContexto();
        _crear = new CrearOrdenServicio.Handler(
            _db,
            new AccesoPublicApi(bd.CrearContextoAcceso()),
            new ClientesPublicApi(bd.CrearContextoClientes()),
            new InventarioPublicApi(_inventario));
        _cambiarEstado = new CambiarEstadoOrdenServicio.Handler(_db);

        _usuarioId = await bd.CrearUsuarioAsync();
        _clienteId = await bd.CrearClienteAsync("Cliente prenda");
        _tecnicaId = await CrearTecnicaAsync();
        _insumoId = await CrearInsumoAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _inventario.DisposeAsync();
    }

    [Fact]
    public async Task RegistrarOrdenConPrendaDelCliente_GuardaNotasEInsumoPrevisto()
    {
        var resultado = await _crear.HandleAsync(Comando(insumoId: _insumoId, notas: "Franela blanca talla M del cliente"));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        await using var verificacion = bd.CrearContextoPersonalizacion();
        var detalle = await verificacion.DetallesOrdenServicio.SingleAsync();
        Assert.Equal(_insumoId, detalle.InsumoId);
        Assert.Equal("Franela blanca talla M del cliente", detalle.Notas);
    }

    [Fact]
    public async Task ConsultarTrazabilidadInsumos_ComparaPrevistoContraMultiplesConsumosYMermasReales()
    {
        var creada = await _crear.HandleAsync(Comando(insumoId: _insumoId, notas: null));
        await RegistrarMovimientoAsync(creada.OrdenId!.Value, MotivoMovimientoInventario.CONSUMO, 2m);
        await RegistrarMovimientoAsync(creada.OrdenId!.Value, MotivoMovimientoInventario.CONSUMO, 0.5m);
        await RegistrarMovimientoAsync(creada.OrdenId!.Value, MotivoMovimientoInventario.MERMA, 0.5m);

        var resultado = await new ConsultarTrazabilidadInsumosOrden.Handler(_db, new InventarioPublicApi(_inventario))
            .HandleAsync(new ConsultarTrazabilidadInsumosOrden.Consulta(creada.OrdenId.Value));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        var insumo = Assert.Single(resultado.Insumos);
        Assert.Equal(_insumoId, insumo.ArticuloId);
        Assert.Equal(1m, insumo.Previsto);
        Assert.Equal(2.5m, insumo.Consumido);
        Assert.Equal(0.5m, insumo.Mermado);
        Assert.Equal(2m, insumo.Diferencia);
        Assert.Equal(3, resultado.Movimientos.Count);
    }

    [Fact]
    public async Task CerrarOrdenConVariacionDePrecio_ActualizaTotalFinalConservandoTotalCotizadoSinAlterarCuentaCliente()
    {
        var creada = await _crear.HandleAsync(Comando(insumoId: _insumoId, notas: null));
        await _cambiarEstado.HandleAsync(new CambiarEstadoOrdenServicio.Command(creada.OrdenId!.Value, EstadoOrdenServicio.EN_PROCESO, null));
        await _cambiarEstado.HandleAsync(new CambiarEstadoOrdenServicio.Command(creada.OrdenId!.Value, EstadoOrdenServicio.LISTO, null));

        await using var cuentasAntes = bd.CrearContextoClientes();
        var movimientosAntes = await cuentasAntes.MovimientosCuentaCliente.CountAsync();

        var cierre = await _cambiarEstado.HandleAsync(
            new CambiarEstadoOrdenServicio.Command(creada.OrdenId!.Value, EstadoOrdenServicio.ENTREGADO, 130m));

        Assert.True(cierre.Exitoso);
        await using var verificacion = bd.CrearContextoPersonalizacion();
        var orden = await verificacion.OrdenesServicio.SingleAsync();
        Assert.Equal(100m, orden.TotalCotizado);
        Assert.Equal(130m, orden.TotalFinal);
        Assert.Equal(EstadoOrdenServicio.ENTREGADO, orden.Estado);

        await using var cuentasDespues = bd.CrearContextoClientes();
        Assert.Equal(movimientosAntes, await cuentasDespues.MovimientosCuentaCliente.CountAsync());
    }

    private CrearOrdenServicio.Command Comando(int? insumoId, string? notas) => new(
        ClienteId: _clienteId,
        CreadoPorUsuarioId: _usuarioId,
        AsignadoAUsuarioId: null,
        SolicitadoEn: null,
        VenceEn: DateTimeOffset.UtcNow.AddDays(5),
        Notas: "Orden con prenda del cliente",
        PagoInicial: 50m,
        MetodoPago: "efectivo",
        ReferenciaPago: null,
        Lineas: [new CrearOrdenServicio.Linea("Estampado en prenda del cliente", 1, 100m, insumoId, [_tecnicaId], notas)]);

    private async Task RegistrarMovimientoAsync(Guid ordenId, MotivoMovimientoInventario motivo, decimal cantidad)
    {
        var movimiento = new MovimientoInventario
        {
            TipoMovimiento = TipoMovimientoInventario.SALIDA,
            Motivo = motivo,
            OcurridoEn = DateTimeOffset.UtcNow,
            Notas = motivo == MotivoMovimientoInventario.MERMA ? "Prueba dañada" : null,
            OrdenServicioId = ordenId,
            RegistradoPorUsuarioId = _usuarioId,
            Detalles = [new DetalleMovimientoInventario { ArticuloId = _insumoId, Cantidad = cantidad, CostoUnitario = 1.20m }]
        };
        _inventario.MovimientosInventario.Add(movimiento);
        await _inventario.SaveChangesAsync();
    }

    private async Task<int> CrearTecnicaAsync()
    {
        await using var db = bd.CrearContextoPersonalizacion();
        var tecnica = new TecnicaPersonalizacion { Nombre = "Sublimación" };
        db.TecnicasPersonalizacion.Add(tecnica);
        await db.SaveChangesAsync();
        return tecnica.Id;
    }

    private async Task<int> CrearInsumoAsync()
    {
        await using var db = bd.CrearContexto();
        var categoria = new CategoriaArticulo { Nombre = "Insumos de sublimación" };
        db.CategoriasArticulo.Add(categoria);
        await db.SaveChangesAsync();
        var articulo = new Articulo
        {
            Codigo = "INS-100",
            Nombre = "Papel de sublimación",
            Unidad = UnidadMedida.HOJA,
            Tipo = ArticuloTipo.INSUMO,
            CostoUnitario = 1.20m,
            CategoriaId = categoria.Id
        };
        db.Articulos.Add(articulo);
        await db.SaveChangesAsync();
        db.Insumos.Add(new Insumo { ArticuloId = articulo.Id, Descripcion = articulo.Nombre });
        await db.SaveChangesAsync();
        return articulo.Id;
    }
}
