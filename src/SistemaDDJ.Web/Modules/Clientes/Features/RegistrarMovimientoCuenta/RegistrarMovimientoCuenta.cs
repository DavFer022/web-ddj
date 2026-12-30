using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Clientes.Features;

namespace SistemaDDJ.Web.Modules.Clientes.Features.RegistrarMovimientoCuenta;

public static class RegistrarMovimientoCuenta
{
    public sealed record Command(
        Guid ClienteId,
        TipoMovimientoCuenta TipoMovimiento,
        decimal Monto,
        string? MetodoPago,
        string? Referencia,
        DateTimeOffset? OcurridoEn,
        string? Notas,
        Guid? OrdenServicioId,
        Guid? MovimientoInventarioId,
        int RegistradoPorUsuarioId,
        bool ConfirmarSobrepago = false);

    public sealed record Resultado(Guid? MovimientoId, IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(ClientesDbContext db, IAccesoPublicApi acceso)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var errores = new List<string>();
            if (comando.Monto <= 0) errores.Add("El monto del movimiento debe ser mayor que 0.");
            if (!await acceso.EstaActivoAsync(comando.RegistradoPorUsuarioId, cancellationToken))
            {
                errores.Add("El usuario que registra el movimiento no existe o está inactivo.");
            }

            var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == comando.ClienteId, cancellationToken);
            if (cliente is null || !cliente.Activo) errores.Add("El cliente no existe o está inactivo.");

            if (comando.TipoMovimiento == TipoMovimientoCuenta.CARGO)
            {
                if ((comando.OrdenServicioId is null) == (comando.MovimientoInventarioId is null))
                {
                    errores.Add(
                        "Un CARGO debe referenciar exactamente una orden de servicio o un movimiento de inventario (venta), nunca ambos.");
                }
                else
                {
                    var ordenId = comando.OrdenServicioId;
                    var ventaId = comando.MovimientoInventarioId;
                    var duplicado = await db.MovimientosCuentaCliente.AnyAsync(
                        m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO
                             && (ordenId.HasValue ? m.OrdenServicioId == ordenId : m.MovimientoInventarioId == ventaId),
                        cancellationToken);
                    if (duplicado) errores.Add("Ya existe un CARGO registrado para esa orden o venta.");
                }
            }
            else if (comando.TipoMovimiento == TipoMovimientoCuenta.PAGO)
            {
                if (comando.OrdenServicioId is not null || comando.MovimientoInventarioId is not null)
                {
                    errores.Add("Un PAGO no puede referenciar una orden ni un movimiento de inventario.");
                }
                if (string.IsNullOrWhiteSpace(comando.MetodoPago))
                {
                    errores.Add("El método de pago es obligatorio.");
                }
                else if (comando.MetodoPago.Trim().Length > 50)
                {
                    errores.Add("El método de pago no puede superar 50 caracteres.");
                }
                if (comando.Referencia?.Trim().Length > 100)
                {
                    errores.Add("La referencia no puede superar 100 caracteres.");
                }
                if (!errores.Any(e => e.Contains("método de pago", StringComparison.OrdinalIgnoreCase)))
                {
                    var saldo = await SaldosCliente.ObtenerSaldoPendienteAsync(db, comando.ClienteId, cancellationToken);
                    if (comando.Monto > saldo && !comando.ConfirmarSobrepago)
                    {
                        errores.Add(
                            $"El pago ({comando.Monto:0.00}) supera el saldo pendiente actual ({saldo:0.00}). " +
                            "Confirma expresamente el sobrepago para registrarlo a favor del cliente.");
                    }
                }
            }
            else
            {
                errores.Add("El tipo de movimiento no es válido.");
            }

            if (errores.Count > 0) return new Resultado(null, errores);

            var movimiento = new MovimientoCuentaCliente
            {
                TipoMovimiento = comando.TipoMovimiento,
                Monto = comando.Monto,
                MetodoPago = comando.TipoMovimiento == TipoMovimientoCuenta.PAGO
                    ? comando.MetodoPago!.Trim()
                    : null,
                Referencia = string.IsNullOrWhiteSpace(comando.Referencia) ? null : comando.Referencia.Trim(),
                OcurridoEn = comando.OcurridoEn ?? DateTimeOffset.UtcNow,
                Notas = string.IsNullOrWhiteSpace(comando.Notas) ? null : comando.Notas.Trim(),
                ClienteId = comando.ClienteId,
                OrdenServicioId = comando.TipoMovimiento == TipoMovimientoCuenta.CARGO ? comando.OrdenServicioId : null,
                MovimientoInventarioId = comando.TipoMovimiento == TipoMovimientoCuenta.CARGO
                    ? comando.MovimientoInventarioId
                    : null,
                RegistradoPorUsuarioId = comando.RegistradoPorUsuarioId
            };
            db.MovimientosCuentaCliente.Add(movimiento);
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado(movimiento.Id, []);
        }
    }
}
