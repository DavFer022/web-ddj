using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Acceso.Features;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Features;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Inventario.Entities;
using SistemaDDJ.Web.Modules.Inventario.Features;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ActualizarOrdenServicio;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CambiarEstadoOrdenServicio;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ConsultarOrdenesServicio;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CrearOrdenServicio;

namespace SistemaDDJ.Tests.Personalizacion;

[Collection(ColeccionPersonalizacion.Nombre)]
public sealed class OrdenesServicioTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private PersonalizacionDbContext _db = null!;
    private ClientesDbContext _clientesDb = null!;
    private CrearOrdenServicio.Handler _crear = null!;
    private ActualizarOrdenServicio.Handler _actualizar = null!;
    private CambiarEstadoOrdenServicio.Handler _cambiarEstado = null!;
    private int _usuarioId;
    private Guid _clienteId;
    private int _tecnicaId;
    private int _insumoId;

    public async Task InitializeAsync()
    {
        await bd.LimpiarAsync();
        _db = bd.CrearContextoPersonalizacion();
        _clientesDb = bd.CrearContextoClientes();
        var acceso = new AccesoPublicApi(bd.CrearContextoAcceso());
        var clientes = new ClientesPublicApi(_clientesDb);
        var inventario = new InventarioPublicApi(bd.CrearContexto());
        _crear = new CrearOrdenServicio.Handler(_db, acceso, clientes, inventario);
        _actualizar = new ActualizarOrdenServicio.Handler(_db, acceso, clientes, inventario);
        _cambiarEstado = new CambiarEstadoOrdenServicio.Handler(_db);

        _usuarioId = await bd.CrearUsuarioAsync();
        _clienteId = await bd.CrearClienteAsync("María Pérez");
        _tecnicaId = await CrearTecnicaAsync("DTF");
        _insumoId = await CrearInsumoAsync("INS-001", "Papel de sublimación");
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _clientesDb.DisposeAsync();
    }

    [Fact]
    public async Task CrearOrden_ConPagoInicialMinimo50Porciento_GeneraNumeroOrdenCargoYPagoInicial()
    {
        var resultado = await _crear.HandleAsync(Comando(pagoInicial: 50m));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        await using var verificacion = bd.CrearContextoPersonalizacion();
        var orden = await verificacion.OrdenesServicio
            .Include(o => o.Detalles)
            .SingleAsync();
        Assert.Equal(resultado.OrdenId, orden.Id);
        Assert.StartsWith("OS-", orden.NumeroOrden);
        Assert.Equal(EstadoOrdenServicio.PENDIENTE, orden.Estado);
        Assert.Equal(100m, orden.TotalCotizado);
        Assert.Equal(2, orden.Detalles.Count);
        Assert.Equal(2, await verificacion.LineasOrdenTecnica.CountAsync());

        await using var cuentas = bd.CrearContextoClientes();
        var movimientos = await cuentas.MovimientosCuentaCliente.ToListAsync();
        Assert.Equal(2, movimientos.Count);
        Assert.Contains(movimientos, m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO && m.Monto == 100m);
        Assert.Contains(movimientos, m => m.TipoMovimiento == TipoMovimientoCuenta.PAGO && m.Monto == 50m && m.MetodoPago == "efectivo");
    }

    [Fact]
    public async Task MigracionPersonalizacion_EliminaColumnaDeUsuarioAsignado()
    {
        var columnas = await _db.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns " +
                "WHERE table_schema = 'personalizacion' AND table_name = 'orden_servicio' " +
                "AND column_name = 'asignado_a_usuario_id'")
            .SingleAsync();

        Assert.Equal(0, columnas);
    }

    [Fact]
    public async Task CrearOrden_PersisteArticuloYOrigenDelArticuloEnLaLinea()
    {
        var comando = Comando(pagoInicial: 50m) with
        {
            Lineas =
            [
                new CrearOrdenServicio.Linea(
                    "Franela", true, "Estampado en el pecho", 1, 100m, _insumoId, [_tecnicaId], "Talla M")
            ]
        };

        var resultado = await _crear.HandleAsync(comando);

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        await using var verificacion = bd.CrearContextoPersonalizacion();
        var orden = await verificacion.OrdenesServicio.Include(o => o.Detalles).SingleAsync();
        var detalle = Assert.Single(orden.Detalles);
        Assert.Equal("Franela", detalle.Articulo);
        Assert.True(detalle.EsAportadoPorCliente);

        var consultadas = await new ConsultarOrdenesServicio.Handler(verificacion)
            .HandleAsync(new ConsultarOrdenesServicio.Consulta(null, null, resultado.OrdenId));
        var linea = Assert.Single(Assert.Single(consultadas).Lineas);
        Assert.Equal("Franela", linea.Articulo);
        Assert.True(linea.EsAportadoPorCliente);
    }

    [Fact]
    public async Task CrearOrden_SinArticuloEnUnaLinea_EsRechazada()
    {
        var comando = Comando(pagoInicial: 50m) with
        {
            Lineas =
            [
                new CrearOrdenServicio.Linea(
                    "", false, "Estampado en el pecho", 1, 100m, _insumoId, [_tecnicaId], null)
            ]
        };

        var resultado = await _crear.HandleAsync(comando);

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("artículo", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CrearOrden_ConPagoInicialMenorAl50Porciento_EsRechazada()
    {
        var resultado = await _crear.HandleAsync(Comando(pagoInicial: 49.99m));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("50%"));
        await using var verificacion = bd.CrearContextoPersonalizacion();
        Assert.Equal(0, await verificacion.OrdenesServicio.CountAsync());
        await using var cuentas = bd.CrearContextoClientes();
        Assert.Equal(0, await cuentas.MovimientosCuentaCliente.CountAsync());
    }

    [Fact]
    public async Task CrearOrden_SinLineas_EsRechazada()
    {
        var resultado = await _crear.HandleAsync(Comando(pagoInicial: 50m) with { Lineas = [] });

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("línea"));
    }

    [Fact]
    public async Task CrearOrden_ConTecnicaInactiva_EsRechazada()
    {
        await using (var db = bd.CrearContextoPersonalizacion())
        {
            var tecnica = await db.TecnicasPersonalizacion.SingleAsync();
            tecnica.Activo = false;
            await db.SaveChangesAsync();
        }

        var resultado = await _crear.HandleAsync(Comando(pagoInicial: 50m));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("técnica"));
    }

    [Fact]
    public async Task CrearOrden_ConVencimientoAnteriorALaSolicitud_EsRechazada()
    {
        var comando = Comando(pagoInicial: 50m) with
        {
            SolicitadoEn = DateTimeOffset.UtcNow,
            VenceEn = DateTimeOffset.UtcNow.AddDays(-1)
        };

        var resultado = await _crear.HandleAsync(comando);

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("entrega"));
    }

    [Fact]
    public async Task ActualizarOrden_EnPendiente_ActualizaLineasYRecalculaTotal()
    {
        var creada = await _crear.HandleAsync(Comando(pagoInicial: 50m));

        var resultado = await _actualizar.HandleAsync(new ActualizarOrdenServicio.Command(
            creada.OrdenId!.Value,
            _usuarioId,
            DateTimeOffset.UtcNow.AddDays(10),
            "Notas actualizadas",
            [new ActualizarOrdenServicio.Linea("Taza", false, "Estampado único", 1, 80m, _insumoId, [_tecnicaId], null)]));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        await using var verificacion = bd.CrearContextoPersonalizacion();
        var orden = await verificacion.OrdenesServicio.Include(o => o.Detalles).SingleAsync();
        Assert.Equal(80m, orden.TotalCotizado);
        Assert.Single(orden.Detalles);
        Assert.Equal("Notas actualizadas", orden.Notas);
        Assert.Equal("Taza", orden.Detalles[0].Articulo);
        Assert.False(orden.Detalles[0].EsAportadoPorCliente);

        await using var cuentas = bd.CrearContextoClientes();
        var cargo = await cuentas.MovimientosCuentaCliente.SingleAsync(m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO);
        Assert.Equal(80m, cargo.Monto);
    }

    [Fact]
    public async Task ActualizarOrden_EnEstadoListo_EsRechazada()
    {
        var creada = await _crear.HandleAsync(Comando(pagoInicial: 50m));
        await _cambiarEstado.HandleAsync(new CambiarEstadoOrdenServicio.Command(creada.OrdenId!.Value, EstadoOrdenServicio.EN_PROCESO, null));
        await _cambiarEstado.HandleAsync(new CambiarEstadoOrdenServicio.Command(creada.OrdenId!.Value, EstadoOrdenServicio.LISTO, null));

        var resultado = await _actualizar.HandleAsync(new ActualizarOrdenServicio.Command(
            creada.OrdenId!.Value, _usuarioId, DateTimeOffset.UtcNow.AddDays(5), null,
            [new ActualizarOrdenServicio.Linea("Gorra", false, "Otra", 1, 10m, null, [_tecnicaId], null)]));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("abierta") || e.Contains("PENDIENTE") || e.Contains("EN_PROCESO"));
    }

    [Fact]
    public async Task CambiarEstadoOrden_AvanzaEstadosYGuardaTotalFinalSinModificarTotalCotizado()
    {
        var creada = await _crear.HandleAsync(Comando(pagoInicial: 50m));

        var enProceso = await _cambiarEstado.HandleAsync(new CambiarEstadoOrdenServicio.Command(creada.OrdenId!.Value, EstadoOrdenServicio.EN_PROCESO, null));
        var listo = await _cambiarEstado.HandleAsync(new CambiarEstadoOrdenServicio.Command(creada.OrdenId!.Value, EstadoOrdenServicio.LISTO, null));
        var entregado = await _cambiarEstado.HandleAsync(new CambiarEstadoOrdenServicio.Command(creada.OrdenId!.Value, EstadoOrdenServicio.ENTREGADO, 120m));

        Assert.True(enProceso.Exitoso);
        Assert.True(listo.Exitoso);
        Assert.True(entregado.Exitoso);
        await using var verificacion = bd.CrearContextoPersonalizacion();
        var orden = await verificacion.OrdenesServicio.SingleAsync();
        Assert.Equal(EstadoOrdenServicio.ENTREGADO, orden.Estado);
        Assert.Equal(100m, orden.TotalCotizado);
        Assert.Equal(120m, orden.TotalFinal);
    }

    [Fact]
    public async Task CambiarEstadoOrden_SaltoInvalido_EsRechazado()
    {
        var creada = await _crear.HandleAsync(Comando(pagoInicial: 50m));

        var resultado = await _cambiarEstado.HandleAsync(
            new CambiarEstadoOrdenServicio.Command(creada.OrdenId!.Value, EstadoOrdenServicio.ENTREGADO, null));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("estado"));
    }

    private CrearOrdenServicio.Command Comando(decimal pagoInicial) => new(
        ClienteId: _clienteId,
        CreadoPorUsuarioId: _usuarioId,
        SolicitadoEn: null,
        VenceEn: DateTimeOffset.UtcNow.AddDays(7),
        Notas: null,
        PagoInicial: pagoInicial,
        MetodoPago: "efectivo",
        ReferenciaPago: null,
        Lineas:
        [
            new CrearOrdenServicio.Linea("Franela", true, "Estampado DTF pecho", 2, 20m, _insumoId, [_tecnicaId], "Prenda del cliente"),
            new CrearOrdenServicio.Linea("Franela", true, "Estampado DTF espalda", 2, 30m, _insumoId, [_tecnicaId], null)
        ]);

    private async Task<int> CrearTecnicaAsync(string nombre)
    {
        await using var db = bd.CrearContextoPersonalizacion();
        var tecnica = new TecnicaPersonalizacion { Nombre = nombre };
        db.TecnicasPersonalizacion.Add(tecnica);
        await db.SaveChangesAsync();
        return tecnica.Id;
    }

    private async Task<int> CrearInsumoAsync(string codigo, string nombre)
    {
        await using var db = bd.CrearContexto();
        var categoria = new CategoriaArticulo { Nombre = "Insumos de prueba", Tipo = ArticuloTipo.INSUMO };
        db.CategoriasArticulo.Add(categoria);
        await db.SaveChangesAsync();
        var articulo = new Articulo
        {
            Codigo = codigo,
            Nombre = nombre,
            Unidad = UnidadMedida.HOJA,
            CostoUnitario = 1.20m,
            CategoriaId = categoria.Id
        };
        db.Articulos.Add(articulo);
        await db.SaveChangesAsync();
        db.Insumos.Add(new Insumo { ArticuloId = articulo.Id, Descripcion = nombre });
        await db.SaveChangesAsync();
        return articulo.Id;
    }
}
