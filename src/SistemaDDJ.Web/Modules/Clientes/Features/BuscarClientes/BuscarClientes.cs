using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Clientes.Data;

namespace SistemaDDJ.Web.Modules.Clientes.Features.BuscarClientes;

public static class BuscarClientes
{
    public sealed record Consulta(string? Termino, bool SoloActivos = false);

    public sealed record ClienteListadoDto(
        Guid Id,
        string Nombre,
        string? Apellido,
        string? Correo,
        string? Telefono,
        bool Activo,
        decimal SaldoPendiente,
        int SaldoPuntos);

    public sealed class Handler(ClientesDbContext db)
    {
        public async Task<IReadOnlyList<ClienteListadoDto>> HandleAsync(
            Consulta consulta,
            CancellationToken cancellationToken = default)
        {
            var termino = consulta.Termino?.Trim().ToLower();
            var query = db.Clientes.AsNoTracking().AsQueryable();

            if (consulta.SoloActivos) query = query.Where(c => c.Activo);
            if (!string.IsNullOrWhiteSpace(termino))
            {
                query = query.Where(c =>
                    c.Nombre.ToLower().Contains(termino)
                    || (c.Apellido != null && c.Apellido.ToLower().Contains(termino))
                    || (c.Correo != null && c.Correo.ToLower().Contains(termino))
                    || (c.Telefono != null && c.Telefono.ToLower().Contains(termino)));
            }

            var clientes = await query
                .OrderBy(c => c.Nombre)
                .ThenBy(c => c.Apellido)
                .ToListAsync(cancellationToken);

            var ids = clientes.Select(c => c.Id).ToList();
            var movimientosCuenta = await db.MovimientosCuentaCliente.AsNoTracking()
                .Where(m => ids.Contains(m.ClienteId))
                .Select(m => new { m.ClienteId, m.TipoMovimiento, m.Monto })
                .ToListAsync(cancellationToken);
            var movimientosPuntos = await db.MovimientosFidelidadCliente.AsNoTracking()
                .Where(m => ids.Contains(m.ClienteId))
                .Select(m => new { m.ClienteId, m.VariacionPuntos })
                .ToListAsync(cancellationToken);

            return clientes.Select(c => new ClienteListadoDto(
                c.Id,
                c.Nombre,
                c.Apellido,
                c.Correo,
                c.Telefono,
                c.Activo,
                movimientosCuenta.Sum(m => m.ClienteId == c.Id && m.TipoMovimiento == Entities.TipoMovimientoCuenta.CARGO
                    ? m.Monto
                    : m.ClienteId == c.Id ? -m.Monto : 0m),
                movimientosPuntos.Where(m => m.ClienteId == c.Id).Sum(m => (int?)m.VariacionPuntos) ?? 0)).ToList();
        }
    }
}
