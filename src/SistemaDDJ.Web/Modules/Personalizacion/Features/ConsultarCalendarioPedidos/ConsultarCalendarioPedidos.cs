using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.ConsultarCalendarioPedidos;

public static class ConsultarCalendarioPedidos
{
    public enum NivelAlerta
    {
        EN_TIEMPO,
        PROXIMA_A_VENCER,
        VENCIDA
    }

    public sealed record Consulta(DateTimeOffset? Hoy);

    public sealed record PedidoDto(
        Guid OrdenId,
        string NumeroOrden,
        EstadoOrdenServicio Estado,
        DateTimeOffset VenceEn,
        int? AsignadoAUsuarioId,
        NivelAlerta Alerta);

    public sealed record ResumenDto(int Total, int Vencidas, int ProximasAVencer, int EnProceso);

    public sealed record Resultado(IReadOnlyList<PedidoDto> Pedidos, ResumenDto Resumen);

    public sealed class Handler(PersonalizacionDbContext db)
    {
        public async Task<Resultado> HandleAsync(Consulta consulta, CancellationToken cancellationToken = default)
        {
            var hoy = (consulta.Hoy ?? DateTimeOffset.UtcNow).Date;
            var limite = hoy.AddDays(7);

            var activas = await db.OrdenesServicio.AsNoTracking()
                .Where(o => o.Estado != EstadoOrdenServicio.ENTREGADO && o.Estado != EstadoOrdenServicio.CANCELADO)
                .OrderBy(o => o.VenceEn)
                .ToListAsync(cancellationToken);

            var pedidos = activas
                .Select(o =>
                {
                    var nivel = o.VenceEn.Date < hoy
                        ? NivelAlerta.VENCIDA
                        : o.VenceEn.Date <= limite
                            ? NivelAlerta.PROXIMA_A_VENCER
                            : NivelAlerta.EN_TIEMPO;
                    return new PedidoDto(o.Id, o.NumeroOrden, o.Estado, o.VenceEn, o.AsignadoAUsuarioId, nivel);
                })
                .ToList();

            var resumen = new ResumenDto(
                pedidos.Count,
                pedidos.Count(p => p.Alerta == NivelAlerta.VENCIDA),
                pedidos.Count(p => p.Alerta == NivelAlerta.PROXIMA_A_VENCER),
                pedidos.Count(p => p.Estado == EstadoOrdenServicio.EN_PROCESO));

            return new Resultado(pedidos, resumen);
        }
    }
}
