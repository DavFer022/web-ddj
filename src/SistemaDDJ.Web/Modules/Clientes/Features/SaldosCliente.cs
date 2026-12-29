using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;

namespace SistemaDDJ.Web.Modules.Clientes.Features;

// Saldos calculados dinámicamente desde el historial; nunca se persisten.
internal static class SaldosCliente
{
    public static async Task<decimal> ObtenerSaldoPendienteAsync(
        ClientesDbContext db,
        Guid clienteId,
        CancellationToken cancellationToken = default)
    {
        var movimientos = await db.MovimientosCuentaCliente.AsNoTracking()
            .Where(m => m.ClienteId == clienteId)
            .Select(m => new { m.TipoMovimiento, m.Monto })
            .ToListAsync(cancellationToken);

        return movimientos.Sum(m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO ? m.Monto : -m.Monto);
    }

    public static async Task<int> ObtenerSaldoPuntosAsync(
        ClientesDbContext db,
        Guid clienteId,
        CancellationToken cancellationToken = default) =>
        await db.MovimientosFidelidadCliente.AsNoTracking()
            .Where(m => m.ClienteId == clienteId)
            .SumAsync(m => (int?)m.VariacionPuntos, cancellationToken) ?? 0;
}
