using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.ConsultarOrdenesServicio;

public static class ConsultarOrdenesServicio
{
    public sealed record Consulta(EstadoOrdenServicio? Estado, string? Busqueda, Guid? OrdenId = null);

    public sealed record LineaDto(
        int DetalleId,
        string? Articulo,
        bool? EsAportadoPorCliente,
        string Descripcion,
        decimal Cantidad,
        decimal PrecioUnitario,
        int? InsumoId,
        string? Notas,
        IReadOnlyList<int> TecnicaIds);

    public sealed record OrdenDto(
        Guid Id,
        string NumeroOrden,
        EstadoOrdenServicio Estado,
        DateTimeOffset SolicitadoEn,
        DateTimeOffset VenceEn,
        decimal TotalCotizado,
        decimal? TotalFinal,
        string? Notas,
        Guid ClienteId,
        IReadOnlyList<LineaDto> Lineas);

    public sealed class Handler(PersonalizacionDbContext db)
    {
        public async Task<IReadOnlyList<OrdenDto>> HandleAsync(
            Consulta consulta,
            CancellationToken cancellationToken = default)
        {
            var query = db.OrdenesServicio.AsNoTracking().Include(o => o.Detalles).AsQueryable();
            if (consulta.Estado.HasValue) query = query.Where(o => o.Estado == consulta.Estado);
            if (consulta.OrdenId.HasValue) query = query.Where(o => o.Id == consulta.OrdenId.Value);
            if (!string.IsNullOrWhiteSpace(consulta.Busqueda))
            {
                var filtro = consulta.Busqueda.Trim();
                query = query.Where(o => o.NumeroOrden.Contains(filtro));
            }

            var ordenes = await query.OrderByDescending(o => o.SolicitadoEn).ToListAsync(cancellationToken);
            var detalleIds = ordenes.SelectMany(o => o.Detalles.Select(d => d.Id)).ToList();
            var tecnicas = await db.LineasOrdenTecnica.AsNoTracking()
                .Where(l => detalleIds.Contains(l.DetalleOrdenServicioId))
                .ToListAsync(cancellationToken);

            return ordenes.Select(o => new OrdenDto(
                    o.Id,
                    o.NumeroOrden,
                    o.Estado,
                    o.SolicitadoEn,
                    o.VenceEn,
                    o.TotalCotizado,
                    o.TotalFinal,
                    o.Notas,
                    o.ClienteId,
                    o.Detalles.Select(d => new LineaDto(
                        d.Id,
                        d.Articulo,
                        d.EsAportadoPorCliente,
                        d.Descripcion,
                        d.Cantidad,
                        d.PrecioUnitario,
                        d.InsumoId,
                        d.Notas,
                        tecnicas.Where(t => t.DetalleOrdenServicioId == d.Id).Select(t => t.TecnicaId).ToList()))
                    .ToList()))
                .ToList();
        }
    }
}
