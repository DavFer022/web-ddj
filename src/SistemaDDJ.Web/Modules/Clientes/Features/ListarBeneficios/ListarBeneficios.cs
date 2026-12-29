using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Clientes.Data;

namespace SistemaDDJ.Web.Modules.Clientes.Features.ListarBeneficios;

public static class ListarBeneficios
{
    public sealed record Consulta(bool SoloActivos = false);

    public sealed record BeneficioDto(int Id, string Nombre, string? Descripcion, int CostoPuntos, bool Activo);

    public sealed class Handler(ClientesDbContext db)
    {
        public async Task<IReadOnlyList<BeneficioDto>> HandleAsync(
            Consulta consulta,
            CancellationToken cancellationToken = default)
        {
            var query = db.BeneficiosFidelidad.AsNoTracking().AsQueryable();
            if (consulta.SoloActivos) query = query.Where(b => b.Activo);

            return await query
                .OrderBy(b => b.CostoPuntos)
                .ThenBy(b => b.Nombre)
                .Select(b => new BeneficioDto(b.Id, b.Nombre, b.Descripcion, b.CostoPuntos, b.Activo))
                .ToListAsync(cancellationToken);
        }
    }
}
