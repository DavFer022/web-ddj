using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Web.Modules.Inventario.Features.ConsultarReporteCompras;

public static class ConsultarReporteCompras
{
    public const string FormatoFecha = "yyyy-MM-dd";

    public sealed record Consulta(string? Desde, string? Hasta);

    public sealed record Linea(Guid CompraId, DateTimeOffset OcurridoEn, string? Referencia, string Proveedor,
        string Codigo, string Articulo, decimal Cantidad, decimal? CostoUnitario)
    {
        public decimal? Importe => Cantidad * CostoUnitario;
    }

    public sealed record Resultado(IReadOnlyList<Linea> Lineas, string? Error = null)
    {
        public int CantidadCompras => Lineas.Select(l => l.CompraId).Distinct().Count();
        public decimal Total => Lineas.Sum(l => l.Importe ?? 0m);
    }

    public sealed class Handler(InventarioDbContext db)
    {
        public async Task<Resultado> HandleAsync(Consulta consulta, CancellationToken cancellationToken = default)
        {
            if (!InterpretarFecha(consulta.Desde, out var desde) || !InterpretarFecha(consulta.Hasta, out var hasta))
                return new([], "Selecciona dos fechas válidas.");

            if (desde > hasta)
                return new([], "La fecha inicial no puede ser posterior a la final.");

            // Same local dates as the purchase history; PostgreSQL timestamps are compared in UTC.
            var inicio = InicioUtc(desde);
            var compras = db.MovimientosInventario.AsNoTracking()
                .Where(m => m.Motivo == MotivoMovimientoInventario.COMPRA && m.OcurridoEn >= inicio);
            if (hasta < DateOnly.MaxValue)
            {
                var finExclusivo = InicioUtc(hasta.AddDays(1));
                compras = compras.Where(m => m.OcurridoEn < finExclusivo);
            }

            var lineas = await (from compra in compras
                                join proveedor in db.Proveedores on compra.ProveedorId equals (int?)proveedor.Id
                                from detalle in compra.Detalles
                                join articulo in db.Articulos on detalle.ArticuloId equals articulo.Id
                                orderby compra.OcurridoEn, compra.Id, detalle.Id
                                select new Linea(compra.Id, compra.OcurridoEn, compra.Referencia, proveedor.RazonSocial,
                                    articulo.Codigo, articulo.Nombre, detalle.Cantidad, detalle.CostoUnitario))
                .ToListAsync(cancellationToken);

            return new(lineas);
        }

        private static bool InterpretarFecha(string? texto, out DateOnly fecha) =>
            DateOnly.TryParseExact(texto, FormatoFecha, CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha);

        private static DateTimeOffset InicioUtc(DateOnly fecha) =>
            fecha.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
    }
}
