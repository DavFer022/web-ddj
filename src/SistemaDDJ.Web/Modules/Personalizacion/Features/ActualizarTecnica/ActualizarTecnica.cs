using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Personalizacion.Data;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.ActualizarTecnica;

public static class ActualizarTecnica
{
    public sealed record Command(int TecnicaId, string Nombre, string? Descripcion);

    public sealed record Resultado(IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(PersonalizacionDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var nombre = comando.Nombre.Trim();
            var errores = new List<string>();
            var tecnica = await db.TecnicasPersonalizacion
                .FirstOrDefaultAsync(t => t.Id == comando.TecnicaId, cancellationToken);

            if (tecnica is null)
            {
                return new Resultado(["La técnica no existe."]);
            }

            if (nombre.Length is 0) errores.Add("El nombre de la técnica es obligatorio.");
            else if (await db.TecnicasPersonalizacion.AnyAsync(
                t => t.Id != comando.TecnicaId && t.Nombre.ToLower() == nombre.ToLower(), cancellationToken))
            {
                errores.Add("Ya existe otra técnica con ese nombre.");
            }

            if (errores.Count > 0) return new Resultado(errores);

            tecnica.Nombre = nombre;
            tecnica.Descripcion = string.IsNullOrWhiteSpace(comando.Descripcion) ? null : comando.Descripcion.Trim();
            await db.SaveChangesAsync(cancellationToken);

            return new Resultado([]);
        }
    }
}
