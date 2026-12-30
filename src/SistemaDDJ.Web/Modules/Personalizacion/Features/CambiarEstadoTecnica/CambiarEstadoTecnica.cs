using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Personalizacion.Data;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.CambiarEstadoTecnica;

public static class CambiarEstadoTecnica
{
    public sealed record Command(int TecnicaId, bool Activo);

    public sealed record Resultado(IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(PersonalizacionDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var tecnica = await db.TecnicasPersonalizacion
                .FirstOrDefaultAsync(t => t.Id == comando.TecnicaId, cancellationToken);
            if (tecnica is null) return new Resultado(["La técnica no existe."]);

            tecnica.Activo = comando.Activo;
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado([]);
        }
    }
}
