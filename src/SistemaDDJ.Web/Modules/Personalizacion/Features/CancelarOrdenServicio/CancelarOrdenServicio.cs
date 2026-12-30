using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using SistemaDDJ.Web.Modules.Clientes.PublicApi;
using SistemaDDJ.Web.Modules.Inventario.PublicApi;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.CancelarOrdenServicio;

public static class CancelarOrdenServicio
{
    public sealed record Command(Guid OrdenId, int UsuarioId, decimal? MontoRetener, string Motivo);

    public sealed record Resultado(IReadOnlyList<string> Errores, IReadOnlyList<string> Advertencias)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(
        PersonalizacionDbContext db,
        IAccesoPublicApi acceso,
        IInventarioPublicApi inventario,
        IClientesPublicApi clientes)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var orden = await db.OrdenesServicio.FirstOrDefaultAsync(o => o.Id == comando.OrdenId, cancellationToken);
            if (orden is null) return new Resultado(["La orden de servicio no existe."], []);

            if (orden.Estado is not (EstadoOrdenServicio.PENDIENTE or EstadoOrdenServicio.EN_PROCESO or EstadoOrdenServicio.LISTO))
            {
                return new Resultado([$"No se puede cancelar una orden en estado {orden.Estado}."], []);
            }

            if (!await acceso.EstaActivoAsync(comando.UsuarioId, cancellationToken))
            {
                return new Resultado(["El usuario no existe o está inactivo."], []);
            }

            var consumos = await inventario.ListarConsumosPorOrdenAsync(orden.Id, cancellationToken);
            var tieneConsumos = consumos.Count > 0;
            var advertencias = tieneConsumos
                ? new List<string>
                {
                    "La orden tiene consumo o merma de insumos registrados. El inventario no se revierte automáticamente; " +
                    "registra una entrada por reingreso si el material no se usó."
                }
                : [];

            var estadoCuenta = await clientes.ObtenerEstadoCuentaOrdenAsync(
                orden.Id, numeroOrden: orden.NumeroOrden, cancellationToken: cancellationToken);
            var montoRetenido = tieneConsumos ? estadoCuenta.TotalPagado : comando.MontoRetener ?? 0m;

            if (montoRetenido < 0)
            {
                return new Resultado(["El monto retenido no puede ser negativo."], advertencias);
            }
            if (montoRetenido > estadoCuenta.TotalPagado)
            {
                return new Resultado(
                    [$"El monto retenido no puede superar el pago inicial registrado ({estadoCuenta.TotalPagado:C})."],
                    advertencias);
            }

            var nota = string.IsNullOrWhiteSpace(comando.Motivo)
                ? "Orden cancelada"
                : $"Orden cancelada: {comando.Motivo.Trim()}";
            orden.Notas = string.IsNullOrWhiteSpace(orden.Notas) ? nota : $"{orden.Notas} | {nota}";
            orden.Estado = EstadoOrdenServicio.CANCELADO;
            await db.SaveChangesAsync(cancellationToken);

            var ajuste = await clientes.AjustarCargoOrdenAsync(
                orden.Id,
                montoRetenido,
                $"Cancelación de orden: retenido {montoRetenido:C}",
                cancellationToken);
            if (!ajuste.Exitoso) return new Resultado(ajuste.Errores, advertencias);

            return new Resultado([], advertencias);
        }
    }
}
