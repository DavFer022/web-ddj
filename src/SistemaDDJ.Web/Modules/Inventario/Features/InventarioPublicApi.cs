using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;
using SistemaDDJ.Web.Modules.Inventario.PublicApi;

namespace SistemaDDJ.Web.Modules.Inventario.Features;

public sealed class InventarioPublicApi(InventarioDbContext db) : IInventarioPublicApi
{
    public async Task<bool> EsInsumoActivoAsync(int articuloId, CancellationToken cancellationToken = default) =>
        await db.Insumos.AnyAsync(i => i.ArticuloId == articuloId, cancellationToken)
        && await db.Articulos.AnyAsync(
            a => a.Id == articuloId && a.Activo && a.Tipo == ArticuloTipo.INSUMO, cancellationToken);

    public async Task<IReadOnlyList<InsumoResumenDto>> ListarInsumosActivosAsync(
        CancellationToken cancellationToken = default)
    {
        var insumos = await db.Articulos
            .AsNoTracking()
            .Where(a => a.Activo && a.Tipo == ArticuloTipo.INSUMO)
            .OrderBy(a => a.Nombre)
            .Select(a => new InsumoResumenDto(a.Id, a.Codigo, a.Nombre, a.Unidad.ToString(), a.CostoUnitario))
            .ToListAsync(cancellationToken);
        return insumos;
    }

    public async Task<IReadOnlyList<ConsumoOrdenDto>> ListarConsumosPorOrdenAsync(
        Guid ordenServicioId,
        CancellationToken cancellationToken = default)
    {
        var consumos = await (
                from movimiento in db.MovimientosInventario.AsNoTracking()
                where movimiento.OrdenServicioId == ordenServicioId
                      && (movimiento.Motivo == MotivoMovimientoInventario.CONSUMO
                          || movimiento.Motivo == MotivoMovimientoInventario.MERMA)
                from detalle in movimiento.Detalles
                join articulo in db.Articulos on detalle.ArticuloId equals articulo.Id
                orderby movimiento.OcurridoEn, articulo.Nombre
                select new ConsumoOrdenDto(
                    movimiento.Id,
                    movimiento.OcurridoEn,
                    articulo.Id,
                    articulo.Codigo,
                    articulo.Nombre,
                    detalle.Cantidad,
                    movimiento.Motivo == MotivoMovimientoInventario.MERMA))
            .ToListAsync(cancellationToken);
        return consumos;
    }
}
