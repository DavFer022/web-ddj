using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Entities;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.RegistrarTecnica;

public static class RegistrarTecnica
{
    public sealed record Command(string Nombre, string? Descripcion);

    public sealed record Resultado(int? TecnicaId, IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(PersonalizacionDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var nombre = comando.Nombre.Trim();
            var errores = new List<string>();

            if (nombre.Length is 0) errores.Add("El nombre de la técnica es obligatorio.");
            else if (await db.TecnicasPersonalizacion.AnyAsync(t => t.Nombre.ToLower() == nombre.ToLower(), cancellationToken))
            {
                errores.Add("Ya existe una técnica con ese nombre.");
            }

            if (errores.Count > 0) return new Resultado(null, errores);

            var tecnica = new TecnicaPersonalizacion
            {
                Nombre = nombre,
                Descripcion = string.IsNullOrWhiteSpace(comando.Descripcion) ? null : comando.Descripcion.Trim(),
                Activo = true
            };
            db.TecnicasPersonalizacion.Add(tecnica);
            await db.SaveChangesAsync(cancellationToken);

            return new Resultado(tecnica.Id, []);
        }
    }
}
