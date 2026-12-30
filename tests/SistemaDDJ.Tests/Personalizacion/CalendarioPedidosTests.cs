using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ConsultarCalendarioPedidos;

namespace SistemaDDJ.Tests.Personalizacion;

[Collection(ColeccionPersonalizacion.Nombre)]
public sealed class CalendarioPedidosTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private PersonalizacionDbContext _db = null!;
    private int _usuarioId;
    private Guid _clienteId;
    private DateTimeOffset _hoy;

    public async Task InitializeAsync()
    {
        await bd.LimpiarAsync();
        _db = bd.CrearContextoPersonalizacion();
        _usuarioId = await bd.CrearUsuarioAsync();
        _clienteId = await bd.CrearClienteAsync("Cliente calendario");
        _hoy = new DateTimeOffset(2026, 11, 13, 10, 0, 0, TimeSpan.Zero);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public async Task ConsultarCalendario_ClasificaVencidasYProximasAVencerEn7Dias()
    {
        await CrearOrdenAsync(EstadoOrdenServicio.PENDIENTE, _hoy.AddDays(-2));
        await CrearOrdenAsync(EstadoOrdenServicio.EN_PROCESO, _hoy.AddDays(3));
        await CrearOrdenAsync(EstadoOrdenServicio.LISTO, _hoy.AddDays(20));

        var resultado = await new ConsultarCalendarioPedidos.Handler(_db)
            .HandleAsync(new ConsultarCalendarioPedidos.Consulta(_hoy));

        Assert.Equal(3, resultado.Pedidos.Count);
        Assert.Equal(1, resultado.Pedidos.Count(p => p.Alerta == ConsultarCalendarioPedidos.NivelAlerta.VENCIDA));
        Assert.Equal(1, resultado.Pedidos.Count(p => p.Alerta == ConsultarCalendarioPedidos.NivelAlerta.PROXIMA_A_VENCER));
        Assert.Equal(1, resultado.Pedidos.Count(p => p.Alerta == ConsultarCalendarioPedidos.NivelAlerta.EN_TIEMPO));
        Assert.Equal(1, resultado.Resumen.Vencidas);
        Assert.Equal(1, resultado.Resumen.ProximasAVencer);
        Assert.Equal(1, resultado.Resumen.EnProceso);
    }

    [Fact]
    public async Task ConsultarCalendario_ExcluyeEntregadasYCanceladasDeAlertasDeVencimiento()
    {
        await CrearOrdenAsync(EstadoOrdenServicio.ENTREGADO, _hoy.AddDays(-5));
        await CrearOrdenAsync(EstadoOrdenServicio.CANCELADO, _hoy.AddDays(-1));
        await CrearOrdenAsync(EstadoOrdenServicio.PENDIENTE, _hoy.AddDays(1));

        var resultado = await new ConsultarCalendarioPedidos.Handler(_db)
            .HandleAsync(new ConsultarCalendarioPedidos.Consulta(_hoy));

        Assert.Single(resultado.Pedidos);
        Assert.Equal(EstadoOrdenServicio.PENDIENTE, resultado.Pedidos[0].Estado);
        Assert.Equal(0, resultado.Resumen.Vencidas);
    }

    [Fact]
    public async Task ConsultarCalendario_AgrupaPedidosPorFechaDeEntrega()
    {
        var fecha = new DateTimeOffset(_hoy.Date.AddDays(2), TimeSpan.Zero);
        await CrearOrdenAsync(EstadoOrdenServicio.PENDIENTE, fecha);
        await CrearOrdenAsync(EstadoOrdenServicio.PENDIENTE, fecha.AddHours(5));

        var resultado = await new ConsultarCalendarioPedidos.Handler(_db)
            .HandleAsync(new ConsultarCalendarioPedidos.Consulta(_hoy));

        var porFecha = resultado.Pedidos.GroupBy(p => p.VenceEn.Date).ToList();
        Assert.Single(porFecha);
        Assert.Equal(2, porFecha[0].Count());
    }

    private async Task<Guid> CrearOrdenAsync(EstadoOrdenServicio estado, DateTimeOffset venceEn)
    {
        var orden = new OrdenServicio
        {
            Estado = estado,
            SolicitadoEn = _hoy.AddDays(-10),
            VenceEn = venceEn,
            TotalCotizado = 50m,
            ClienteId = _clienteId,
            CreadoPorUsuarioId = _usuarioId
        };
        _db.OrdenesServicio.Add(orden);
        await _db.SaveChangesAsync();
        return orden.Id;
    }
}
