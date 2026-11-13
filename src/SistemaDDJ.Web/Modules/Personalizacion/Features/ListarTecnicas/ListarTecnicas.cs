using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Personalizacion.Data;

namespace SistemaDDJ.Web.Modules.Personalizacion.Features.ListarTecnicas;

public static class ListarTecnicas
{
    public sealed record Consulta(bool SoloActivas);

    public sealed record TecnicaDto(int Id, string Nombre, string? Descripcion, bool Activo);

    public sealed class Handler(PersonalizacionDbContext db)
    {
        public async Task<IReadOnlyList<TecnicaDto>> HandleAsync(
            Consulta consulta,
            CancellationToken cancellationToken = default)
        {
            var query = db.TecnicasPersonalizacion.AsNoTracking();
            if (consulta.SoloActivas) query = query.Where(t => t.Activo);

            return await query
                .OrderBy(t => t.Nombre)
                .Select(t => new TecnicaDto(t.Id, t.Nombre, t.Descripcion, t.Activo))
                .ToListAsync(cancellationToken);
        }
    }
}
