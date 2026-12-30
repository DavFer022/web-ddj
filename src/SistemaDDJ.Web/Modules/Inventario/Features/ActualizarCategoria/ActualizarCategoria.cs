using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Web.Modules.Inventario.Features.ActualizarCategoria;

public static class ActualizarCategoria
{
    public sealed record Command(int CategoriaId, string Nombre, string? Descripcion, ArticuloTipo Tipo);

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

            var nombre = comando.Nombre.Trim();
            var errores = new List<string>();
            if (nombre.Length is 0 or > 100) errores.Add("El nombre es obligatorio y puede tener hasta 100 caracteres.");
            else if (await db.CategoriasArticulo.AnyAsync(
                         c => c.Id != categoria.Id && c.Nombre.ToLower() == nombre.ToLower(), cancellationToken))
            {
                errores.Add("Ya existe una categoría con ese nombre.");
            }
            if (categoria.CategoriaPadreId.HasValue && comando.Tipo != ArticuloTipo.PRODUCTO)
            {
                errores.Add("Una subcategoría solo puede pertenecer a productos.");
            }
            if (categoria.Tipo != comando.Tipo &&
                (await db.Articulos.AnyAsync(a => a.CategoriaId == categoria.Id, cancellationToken)
                 || await db.CategoriasArticulo.AnyAsync(c => c.CategoriaPadreId == categoria.Id, cancellationToken)))
            {
                errores.Add("No se puede cambiar el tipo de una categoría que ya tiene artículos.");
            }

            if (errores.Count > 0) return new Resultado(errores);

            categoria.Nombre = nombre;
            categoria.Descripcion = string.IsNullOrWhiteSpace(comando.Descripcion)
                ? null
                : comando.Descripcion.Trim();
            categoria.Tipo = comando.Tipo;
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado([]);
        }
    }
}
