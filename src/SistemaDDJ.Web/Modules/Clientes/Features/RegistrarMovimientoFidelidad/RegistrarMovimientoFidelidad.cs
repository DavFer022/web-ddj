using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Clientes.Features;

namespace SistemaDDJ.Web.Modules.Clientes.Features.RegistrarMovimientoFidelidad;

public enum OperacionFidelidad
{
    ACUMULAR,
    CANJEAR,
    AJUSTE
}

public static class RegistrarMovimientoFidelidad
{
    public sealed record Command(
        Guid ClienteId,
        OperacionFidelidad Operacion,
        int VariacionPuntos,
        string Motivo,
        int? BeneficioFidelidadId,
        int RegistradoPorUsuarioId,
        DateTimeOffset? OcurridoEn = null);

    public sealed record Resultado(Guid? MovimientoId, int SaldoPuntos, IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(ClientesDbContext db, IAccesoPublicApi acceso)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var errores = new List<string>();
            if (string.IsNullOrWhiteSpace(comando.Motivo)) errores.Add("El motivo del movimiento de puntos es obligatorio.");
            else if (comando.Motivo.Trim().Length > 200) errores.Add("El motivo no puede superar 200 caracteres.");
            if (!await acceso.EstaActivoAsync(comando.RegistradoPorUsuarioId, cancellationToken))
            {
                errores.Add("El usuario que registra el movimiento no existe o está inactivo.");
            }

            var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == comando.ClienteId, cancellationToken);
            if (cliente is null || !cliente.Activo) errores.Add("El cliente no existe o está inactivo.");

            var variacion = comando.VariacionPuntos;
            int? beneficioId = null;

            switch (comando.Operacion)
            {
                case OperacionFidelidad.ACUMULAR:
                    if (variacion <= 0) errores.Add("La acumulación de puntos debe ser mayor que 0.");
                    if (comando.BeneficioFidelidadId is not null)
                    {
                        errores.Add("La acumulación de puntos no se asocia a un beneficio.");
                    }
                    break;

                case OperacionFidelidad.CANJEAR:
                {
                    if (comando.BeneficioFidelidadId is null)
                    {
                        errores.Add("El canje exige seleccionar un beneficio activo.");
                        break;
                    }
                    var beneficio = await db.BeneficiosFidelidad
                        .FirstOrDefaultAsync(b => b.Id == comando.BeneficioFidelidadId, cancellationToken);
                    if (beneficio is null || !beneficio.Activo)
                    {
                        errores.Add("El beneficio no existe o está inactivo.");
                        break;
                    }
                    if (variacion != 0 && variacion != -beneficio.CostoPuntos)
                    {
                        errores.Add("El canje debe descontar exactamente el costo en puntos del beneficio.");
                        break;
                    }
                    var saldoActual = await SaldosCliente.ObtenerSaldoPuntosAsync(db, comando.ClienteId, cancellationToken);
                    if (saldoActual < beneficio.CostoPuntos)
                    {
                        errores.Add(
                            $"Saldo de puntos insuficiente: se requieren {beneficio.CostoPuntos} y el cliente tiene {saldoActual}.");
                        break;
                    }
                    variacion = -beneficio.CostoPuntos;
                    beneficioId = beneficio.Id;
                    break;
                }

                case OperacionFidelidad.AJUSTE:
                    if (variacion == 0) errores.Add("El ajuste de puntos no puede ser 0.");
                    if (comando.BeneficioFidelidadId is not null)
                    {
                        errores.Add("Un ajuste compensatorio no se asocia a un beneficio.");
                    }
                    break;

                default:
                    errores.Add("La operación de fidelidad no es válida.");
                    break;
            }

            if (errores.Count > 0)
            {
                return new Resultado(null,
                    await SaldosCliente.ObtenerSaldoPuntosAsync(db, comando.ClienteId, cancellationToken), errores);
            }

            // Toda corrección es un movimiento nuevo: nunca se borra ni se edita el historial.
            var movimiento = new MovimientoFidelidadCliente
            {
                VariacionPuntos = variacion,
                Motivo = comando.Motivo.Trim(),
                OcurridoEn = comando.OcurridoEn ?? DateTimeOffset.UtcNow,
                ClienteId = comando.ClienteId,
                BeneficioFidelidadId = beneficioId,
                RegistradoPorUsuarioId = comando.RegistradoPorUsuarioId
            };
            db.MovimientosFidelidadCliente.Add(movimiento);
            await db.SaveChangesAsync(cancellationToken);

            var saldo = await SaldosCliente.ObtenerSaldoPuntosAsync(db, comando.ClienteId, cancellationToken);
            return new Resultado(movimiento.Id, saldo, []);
        }
    }
}
