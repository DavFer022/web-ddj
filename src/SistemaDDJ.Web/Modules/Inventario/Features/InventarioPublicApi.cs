using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;
using SistemaDDJ.Web.Modules.Inventario.PublicApi;

namespace SistemaDDJ.Web.Modules.Inventario.Features;

public sealed class InventarioPublicApi(InventarioDbContext db) : IInventarioPublicApi
{
    public async Task<bool> EsInsumoActivoAsync(int articuloId, CancellationToken cancellationToken = default) =>
        await db.Insumos.AnyAsync(i => i.ArticuloId == articuloId, cancellationToken)
        && await (from articulo in db.Articulos
                  join categoria in db.CategoriasArticulo on articulo.CategoriaId equals categoria.Id
                  where articulo.Id == articuloId && articulo.Activo && categoria.Tipo == ArticuloTipo.INSUMO
                  select articulo.Id).AnyAsync(cancellationToken);

    public async Task<IReadOnlyList<InsumoResumenDto>> ListarInsumosActivosAsync(
        CancellationToken cancellationToken = default)
    {
        var insumos = await (from articulo in db.Articulos.AsNoTracking()
                             join categoria in db.CategoriasArticulo on articulo.CategoriaId equals categoria.Id
                             where articulo.Activo && categoria.Tipo == ArticuloTipo.INSUMO
                             orderby articulo.Nombre
                             select new InsumoResumenDto(
                                 articulo.Id,
                                 articulo.Codigo,
                                 articulo.Nombre,
                                 articulo.Unidad.ToString(),
                                 articulo.CostoUnitario))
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

    public async Task<IReadOnlyList<VentaClienteDto>> ListarVentasPorClienteAsync(
        Guid clienteId,
        CancellationToken cancellationToken = default)
    {
        var ventas = await (
                from movimiento in db.MovimientosInventario.AsNoTracking()
                where movimiento.ClienteId == clienteId
                      && movimiento.Motivo == MotivoMovimientoInventario.VENTA
                orderby movimiento.OcurridoEn descending
                select new VentaClienteDto(
                    movimiento.Id,
                    movimiento.OcurridoEn,
                    movimiento.Referencia,
                    movimiento.Detalles.Sum(d => d.Cantidad * (d.PrecioUnitario ?? 0m))))
            .ToListAsync(cancellationToken);
        return ventas;
    }
}
