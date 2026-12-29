using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Clientes.PublicApi;

namespace SistemaDDJ.Web.Modules.Clientes.Features.ConsultarFichaCliente;

public static class ConsultarFichaCliente
{
    public sealed record Consulta(Guid ClienteId);

    public sealed record MovimientoCuentaDto(
        Guid Id,
        TipoMovimientoCuenta TipoMovimiento,
        decimal Monto,
        string? MetodoPago,
        string? Referencia,
        DateTimeOffset OcurridoEn,
        string? Notas,
        Guid? OrdenServicioId,
        Guid? MovimientoInventarioId,
        int RegistradoPorUsuarioId);

    public sealed record MovimientoFidelidadDto(
        Guid Id,
        int VariacionPuntos,
        string Motivo,
        DateTimeOffset OcurridoEn,
        int? BeneficioFidelidadId,
        string? NombreBeneficio,
        int RegistradoPorUsuarioId);

    public sealed record FichaClienteDto(
        ClienteResumenDto Cliente,
        decimal SaldoPendiente,
        int SaldoPuntos,
        IReadOnlyList<MovimientoCuentaDto> MovimientosCuenta,
        IReadOnlyList<MovimientoFidelidadDto> MovimientosFidelidad);

    public sealed class Handler(ClientesDbContext db)
    {
        public async Task<FichaClienteDto?> HandleAsync(
            Consulta consulta,
            CancellationToken cancellationToken = default)
        {
            var cliente = await db.Clientes.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == consulta.ClienteId, cancellationToken);
            if (cliente is null) return null;

            var cuenta = await db.MovimientosCuentaCliente.AsNoTracking()
                .Where(m => m.ClienteId == consulta.ClienteId)
                .OrderByDescending(m => m.OcurridoEn)
                .ThenByDescending(m => m.Id)
                .ToListAsync(cancellationToken);
            var fidelidad = await (from movimiento in db.MovimientosFidelidadCliente.AsNoTracking()
                                   where movimiento.ClienteId == consulta.ClienteId
                                   join beneficio in db.BeneficiosFidelidad.AsNoTracking()
                                       on movimiento.BeneficioFidelidadId equals beneficio.Id
                                       into beneficios
                                   from beneficio in beneficios.DefaultIfEmpty()
                                   orderby movimiento.OcurridoEn descending, movimiento.Id descending
                                   select new MovimientoFidelidadDto(
                                       movimiento.Id,
                                       movimiento.VariacionPuntos,
                                       movimiento.Motivo,
                                       movimiento.OcurridoEn,
                                       movimiento.BeneficioFidelidadId,
                                       beneficio != null ? beneficio.Nombre : null,
                                       movimiento.RegistradoPorUsuarioId))
                .ToListAsync(cancellationToken);

            var saldoPendiente = cuenta.Sum(m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO ? m.Monto : -m.Monto);
            var saldoPuntos = fidelidad.Sum(m => m.VariacionPuntos);

            return new FichaClienteDto(
                new ClienteResumenDto(
                    cliente.Id, cliente.Nombre, cliente.Apellido, cliente.Correo, cliente.Telefono, cliente.Activo),
                saldoPendiente,
                saldoPuntos,
                cuenta.Select(m => new MovimientoCuentaDto(
                    m.Id, m.TipoMovimiento, m.Monto, m.MetodoPago, m.Referencia, m.OcurridoEn, m.Notas,
                    m.OrdenServicioId, m.MovimientoInventarioId, m.RegistradoPorUsuarioId)).ToList(),
                fidelidad);
        }
    }
}
