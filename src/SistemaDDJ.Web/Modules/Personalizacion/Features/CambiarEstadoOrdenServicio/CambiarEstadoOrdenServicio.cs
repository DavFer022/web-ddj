using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.CambiarEstadoOrdenServicio;

public static class CambiarEstadoOrdenServicio
{
    public sealed record Command(Guid OrdenId, EstadoOrdenServicio NuevoEstado, decimal? TotalFinal);

    public sealed record Resultado(IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(PersonalizacionDbContext db)
    {
        private static readonly Dictionary<EstadoOrdenServicio, EstadoOrdenServicio[]> Transiciones = new()
        {
            [EstadoOrdenServicio.PENDIENTE] = [EstadoOrdenServicio.EN_PROCESO],
            [EstadoOrdenServicio.EN_PROCESO] = [EstadoOrdenServicio.LISTO],
            [EstadoOrdenServicio.LISTO] = [EstadoOrdenServicio.ENTREGADO],
            [EstadoOrdenServicio.ENTREGADO] = [],
            [EstadoOrdenServicio.CANCELADO] = []
        };

        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var orden = await db.OrdenesServicio.FirstOrDefaultAsync(o => o.Id == comando.OrdenId, cancellationToken);
            if (orden is null) return new Resultado(["La orden de servicio no existe."]);

            if (!Transiciones[orden.Estado].Contains(comando.NuevoEstado))
            {
                return new Resultado(
                    [$"No se puede cambiar el estado de la orden de {orden.Estado} a {comando.NuevoEstado}."]);
            }

            if (comando.TotalFinal is < 0)
            {
                return new Resultado(["El total final no puede ser negativo."]);
            }

            if (comando.NuevoEstado is EstadoOrdenServicio.LISTO or EstadoOrdenServicio.ENTREGADO)
            {
                orden.TotalFinal = comando.TotalFinal ?? orden.TotalCotizado;
            }

            orden.Estado = comando.NuevoEstado;
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado([]);
        }
    }
}
