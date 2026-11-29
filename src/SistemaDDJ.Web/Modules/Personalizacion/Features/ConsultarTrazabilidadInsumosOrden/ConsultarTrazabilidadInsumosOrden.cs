using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.PublicApi;
using SistemaDDJ.Web.Modules.Personalizacion.Data;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.ConsultarTrazabilidadInsumosOrden;

public static class ConsultarTrazabilidadInsumosOrden
{
    public sealed record Consulta(Guid OrdenId);

    public sealed record InsumoPrevistoDto(
        int ArticuloId,
        string Codigo,
        string Nombre,
        decimal Previsto,
        decimal Consumido,
        decimal Mermado,
        decimal Diferencia,
        string? NotasPrenda);

    public sealed record MovimientoDto(
        Guid MovimientoId,
        DateTimeOffset OcurridoEn,
        string Codigo,
        string Nombre,
        decimal Cantidad,
        bool EsMerma);

    public sealed record Resultado(
        Guid? OrdenId,
        string? NumeroOrden,
        decimal? TotalCotizado,
        decimal? TotalFinal,
        IReadOnlyList<InsumoPrevistoDto> Insumos,
        IReadOnlyList<MovimientoDto> Movimientos,
        IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(PersonalizacionDbContext db, IInventarioPublicApi inventario)
    {
        public async Task<Resultado> HandleAsync(Consulta consulta, CancellationToken cancellationToken = default)
        {
            var orden = await db.OrdenesServicio.AsNoTracking()
                .Include(o => o.Detalles)
                .FirstOrDefaultAsync(o => o.Id == consulta.OrdenId, cancellationToken);
            if (orden is null)
            {
                return new Resultado(null, null, null, null, [], [], ["La orden de servicio no existe."]);
            }

            var consumos = await inventario.ListarConsumosPorOrdenAsync(orden.Id, cancellationToken);

            var insumos = orden.Detalles
                .Where(d => d.InsumoId.HasValue)
                .GroupBy(d => d.InsumoId!.Value)
                .Select(g =>
                {
                    var movimientos = consumos.Where(c => c.ArticuloId == g.Key).ToList();
                    var previsto = g.Sum(d => d.Cantidad);
                    var consumido = movimientos.Where(m => !m.EsMerma).Sum(m => m.Cantidad);
                    var mermado = movimientos.Where(m => m.EsMerma).Sum(m => m.Cantidad);
                    return new InsumoPrevistoDto(
                        g.Key,
                        movimientos.FirstOrDefault()?.Codigo ?? $"#{g.Key}",
                        movimientos.FirstOrDefault()?.Nombre ?? $"Insumo {g.Key}",
                        previsto,
                        consumido,
                        mermado,
                        consumido + mermado - previsto,
                        string.Join(" | ", g.Select(d => d.Notas).Where(n => !string.IsNullOrWhiteSpace(n))));
                })
                .OrderBy(i => i.Nombre)
                .ToList();

            var movimientosDto = consumos
                .Select(c => new MovimientoDto(c.MovimientoId, c.OcurridoEn, c.Codigo, c.Nombre, c.Cantidad, c.EsMerma))
                .ToList();

            return new Resultado(
                orden.Id,
                orden.NumeroOrden,
                orden.TotalCotizado,
                orden.TotalFinal,
                insumos,
                movimientosDto,
                []);
        }
    }
}
