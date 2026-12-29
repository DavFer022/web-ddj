using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Clientes.Data;

namespace SistemaDDJ.Web.Modules.Clientes.Features.CambiarEstadoBeneficio;

public static class CambiarEstadoBeneficio
{
    public sealed record Command(int BeneficioId, bool Activo);

    public sealed record Resultado(IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(ClientesDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var beneficio = await db.BeneficiosFidelidad
                .FirstOrDefaultAsync(b => b.Id == comando.BeneficioId, cancellationToken);
            if (beneficio is null) return new Resultado(["El beneficio no existe."]);

            beneficio.Activo = comando.Activo;
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado([]);
        }
    }
}
