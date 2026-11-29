using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using SistemaDDJ.Web.Modules.Clientes.PublicApi;
using SistemaDDJ.Web.Modules.Inventario.PublicApi;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.ActualizarOrdenServicio;

public static class ActualizarOrdenServicio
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
        Guid OrdenId,
        int UsuarioId,
        DateTimeOffset VenceEn,
        string? Notas,
        IReadOnlyList<Linea> Lineas);

    public sealed record Resultado(IReadOnlyList<string> Errores)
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
            var orden = await db.OrdenesServicio
                .Include(o => o.Detalles)
                .FirstOrDefaultAsync(o => o.Id == comando.OrdenId, cancellationToken);
            if (orden is null) return new Resultado(["La orden de servicio no existe."]);

            if (orden.Estado is not (EstadoOrdenServicio.PENDIENTE or EstadoOrdenServicio.EN_PROCESO))
            {
                return new Resultado(["Solo se pueden editar las líneas de una orden abierta (PENDIENTE o EN_PROCESO)."]);
            }

            var errores = new List<string>();
            if (!await acceso.EstaActivoAsync(comando.UsuarioId, cancellationToken))
            {
                errores.Add("El usuario no existe o está inactivo.");
            }
            if (comando.VenceEn < orden.SolicitadoEn)
            {
                errores.Add("La fecha de entrega no puede ser anterior a la fecha de solicitud.");
            }
            if (comando.Lineas is null || comando.Lineas.Count == 0)
            {
                errores.Add("La orden debe conservar al menos una línea de detalle.");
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

            if (errores.Count > 0) return new Resultado(errores);

            var detalleIds = orden.Detalles.Select(d => d.Id).ToList();
            db.LineasOrdenTecnica.RemoveRange(
                await db.LineasOrdenTecnica.Where(l => detalleIds.Contains(l.DetalleOrdenServicioId)).ToListAsync(cancellationToken));
            db.DetallesOrdenServicio.RemoveRange(orden.Detalles);
            await db.SaveChangesAsync(cancellationToken);

            orden.Detalles = lineas.Select(l => new DetalleOrdenServicio
            {
                OrdenServicioId = orden.Id,
                InsumoId = l.InsumoId,
                Articulo = l.Articulo.Trim(),
                EsAportadoPorCliente = l.EsAportadoPorCliente,
                Descripcion = l.Descripcion.Trim(),
                Cantidad = l.Cantidad,
                PrecioUnitario = l.PrecioUnitario,
                Notas = string.IsNullOrWhiteSpace(l.Notas) ? null : l.Notas.Trim()
            }).ToList();
            orden.TotalCotizado = totalCotizado;
            orden.VenceEn = comando.VenceEn;
            orden.Notas = string.IsNullOrWhiteSpace(comando.Notas) ? null : comando.Notas.Trim();
            db.DetallesOrdenServicio.AddRange(orden.Detalles);
            await db.SaveChangesAsync(cancellationToken);

            db.LineasOrdenTecnica.AddRange(orden.Detalles.SelectMany(detalle =>
                (lineas[orden.Detalles.IndexOf(detalle)].TecnicaIds ?? [])
                .Select(tecnicaId => new LineaOrdenTecnica
                {
                    DetalleOrdenServicioId = detalle.Id,
                    TecnicaId = tecnicaId
                })));
            await db.SaveChangesAsync(cancellationToken);

            var cuenta = await clientes.AjustarCargoOrdenAsync(
                orden.Id,
                totalCotizado,
                "Ajuste de cargo por edición de líneas de la orden",
                cancellationToken);
            if (!cuenta.Exitoso)
            {
                return new Resultado(cuenta.Errores);
            }

            return new Resultado([]);
        }
    }
}
