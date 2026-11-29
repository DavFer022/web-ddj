using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.Data;

namespace SistemaDDJ.Web.Modules.Inventario.Features.CambiarEstadoCategoria;

public static class CambiarEstadoCategoria
{
    public sealed record Command(int CategoriaId, bool Activa);

    public sealed record Resultado(IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(InventarioDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var categoria = await db.CategoriasArticulo
                .FirstOrDefaultAsync(c => c.Id == comando.CategoriaId, cancellationToken);
            if (categoria is null) return new Resultado(["La categoría no existe."]);

            categoria.Activo = comando.Activa;
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado([]);
        }
    }
}
