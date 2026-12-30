using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using SistemaDDJ.Web.Modules.Clientes.PublicApi;
using SistemaDDJ.Web.Modules.Inventario.PublicApi;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.CrearOrdenServicio;

public static class CrearOrdenServicio
{
    public sealed record Linea(
        string Articulo,
        bool? EsAportadoPorCliente,
        string Descripcion,
        decimal Cantidad,
        decimal PrecioUnitario,
        int? InsumoId,
        IReadOnlyList<int> TecnicaIds,
        string? Notas);

    public sealed record Command(
        Guid ClienteId,
        int CreadoPorUsuarioId,
        DateTimeOffset? SolicitadoEn,
        DateTimeOffset VenceEn,
        string? Notas,
        decimal PagoInicial,
        string MetodoPago,
        string? ReferenciaPago,
        IReadOnlyList<Linea> Lineas);

    public sealed record Resultado(Guid? OrdenId, string? NumeroOrden, IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(
        PersonalizacionDbContext db,
        IAccesoPublicApi acceso,
        IClientesPublicApi clientes,
        IInventarioPublicApi inventario)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var errores = new List<string>();

            if (await clientes.ObtenerActivoAsync(comando.ClienteId, cancellationToken) is null)
            {
                errores.Add("El cliente no existe o está inactivo.");
            }
            if (!await acceso.EstaActivoAsync(comando.CreadoPorUsuarioId, cancellationToken))
            {
                errores.Add("El usuario que crea la orden no existe o está inactivo.");
            }

            var solicitadoEn = comando.SolicitadoEn ?? DateTimeOffset.UtcNow;
            if (comando.VenceEn < solicitadoEn)
            {
                errores.Add("La fecha de entrega no puede ser anterior a la fecha de solicitud.");
            }

            if (comando.Lineas is null || comando.Lineas.Count == 0)
            {
                errores.Add("La orden debe tener al menos una línea de detalle.");
            }

            var lineas = comando.Lineas ?? [];
            foreach (var linea in lineas)
            {
                if (string.IsNullOrWhiteSpace(linea.Articulo)) errores.Add("Cada línea requiere indicar el artículo o producto.");
                else if (linea.Articulo.Length > 150) errores.Add("El artículo o producto no puede superar 150 caracteres.");
                if (string.IsNullOrWhiteSpace(linea.Descripcion)) errores.Add("Cada línea requiere una descripción.");
                if (linea.Cantidad <= 0) errores.Add("La cantidad de cada línea debe ser mayor que 0.");
                if (linea.PrecioUnitario < 0) errores.Add("El precio unitario no puede ser negativo.");
            }

            var totalCotizado = Math.Round(lineas.Sum(l => l.Cantidad * l.PrecioUnitario), 2);
            if (totalCotizado <= 0) errores.Add("El total cotizado debe ser mayor que 0.");

            var insumoIds = lineas.Where(l => l.InsumoId.HasValue).Select(l => l.InsumoId!.Value).Distinct();
            foreach (var insumoId in insumoIds)
            {
                if (!await inventario.EsInsumoActivoAsync(insumoId, cancellationToken))
                {
                    errores.Add($"El insumo {insumoId} no existe o está inactivo.");
                }
            }

            var tecnicaIds = lineas.SelectMany(l => l.TecnicaIds ?? []).Distinct().ToList();
            if (tecnicaIds.Count != await db.TecnicasPersonalizacion
                    .CountAsync(t => tecnicaIds.Contains(t.Id) && t.Activo, cancellationToken))
            {
                errores.Add("Alguna técnica no existe o está inactiva.");
            }

            if (comando.PagoInicial < Math.Round(totalCotizado * 0.5m, 2))
            {
                errores.Add("El pago inicial debe ser al menos el 50% del total cotizado.");
            }
            if (string.IsNullOrWhiteSpace(comando.MetodoPago))
            {
                errores.Add("El método de pago del inicial es obligatorio.");
            }

            if (errores.Count > 0) return new Resultado(null, null, errores);

            var orden = new OrdenServicio
            {
                Estado = EstadoOrdenServicio.PENDIENTE,
                SolicitadoEn = solicitadoEn,
                VenceEn = comando.VenceEn,
                TotalCotizado = totalCotizado,
                Notas = string.IsNullOrWhiteSpace(comando.Notas) ? null : comando.Notas.Trim(),
                ClienteId = comando.ClienteId,
                CreadoPorUsuarioId = comando.CreadoPorUsuarioId,
                Detalles = lineas.Select(l => new DetalleOrdenServicio
                {
                    InsumoId = l.InsumoId,
                    Articulo = l.Articulo.Trim(),
                    EsAportadoPorCliente = l.EsAportadoPorCliente,
                    Descripcion = l.Descripcion.Trim(),
                    Cantidad = l.Cantidad,
                    PrecioUnitario = l.PrecioUnitario,
                    Notas = string.IsNullOrWhiteSpace(l.Notas) ? null : l.Notas.Trim()
                }).ToList()
            };
            db.OrdenesServicio.Add(orden);
            await db.SaveChangesAsync(cancellationToken);

            db.LineasOrdenTecnica.AddRange(orden.Detalles.SelectMany(detalle =>
                (lineas[orden.Detalles.IndexOf(detalle)].TecnicaIds ?? [])
                .Select(tecnicaId => new LineaOrdenTecnica
                {
                    DetalleOrdenServicioId = detalle.Id,
                    TecnicaId = tecnicaId
                })));
            await db.SaveChangesAsync(cancellationToken);

            var cuenta = await clientes.RegistrarCargoYPagoInicialOrdenAsync(
                comando.ClienteId,
                orden.Id,
                totalCotizado,
                comando.PagoInicial,
                comando.MetodoPago,
                comando.ReferenciaPago,
                comando.CreadoPorUsuarioId,
                numeroOrden: orden.NumeroOrden,
                cancellationToken: cancellationToken);
            if (!cuenta.Exitoso)
            {
                await EliminarOrdenAsync(orden, cancellationToken);
                return new Resultado(null, null, cuenta.Errores);
            }

            return new Resultado(orden.Id, orden.NumeroOrden, []);
        }

        // Compensación: si la cuenta del cliente no pudo registrarse, no debe quedar la orden creada.
        private async Task EliminarOrdenAsync(OrdenServicio orden, CancellationToken cancellationToken)
        {
            var detalleIds = orden.Detalles.Select(d => d.Id).ToList();
            db.LineasOrdenTecnica.RemoveRange(
                await db.LineasOrdenTecnica.Where(l => detalleIds.Contains(l.DetalleOrdenServicioId)).ToListAsync(cancellationToken));
            db.DetallesOrdenServicio.RemoveRange(orden.Detalles);
            db.OrdenesServicio.Remove(orden);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
