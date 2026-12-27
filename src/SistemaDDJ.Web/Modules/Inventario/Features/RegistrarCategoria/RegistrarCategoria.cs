using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Web.Modules.Inventario.Features.RegistrarCategoria;

public static class RegistrarCategoria
{
    private static readonly HashSet<string> BasesProducto = new(StringComparer.OrdinalIgnoreCase)
    {
        "Ropa", "Accesorios", "Higiene"
    };

    public sealed record Command(string Nombre, string? Descripcion, ArticuloTipo Tipo, int? CategoriaPadreId = null);

    public sealed record Resultado(int? CategoriaId, IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(InventarioDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var nombre = comando.Nombre.Trim();
            var errores = new List<string>();

            if (nombre.Length is 0) errores.Add("El nombre es obligatorio.");
            else if (await db.CategoriasArticulo.AnyAsync(c => c.Nombre.ToLower() == nombre.ToLower(), cancellationToken))
            {
                errores.Add("Ya existe una categoría con ese nombre.");
            }

            if (comando.Tipo == ArticuloTipo.INSUMO)
            {
                if (comando.CategoriaPadreId.HasValue)
                    errores.Add("Las categorías de insumo no admiten subcategorías.");
            }
            else if (comando.CategoriaPadreId.HasValue)
            {
                var padre = await db.CategoriasArticulo.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == comando.CategoriaPadreId.Value, cancellationToken);
                if (padre is null || !padre.Activo || padre.Tipo != ArticuloTipo.PRODUCTO || padre.CategoriaPadreId.HasValue)
                {
                    errores.Add("Selecciona una categoría base activa para la subcategoría.");
                }
            }
            else if (!BasesProducto.Contains(nombre))
            {
                errores.Add("Para registrar una subcategoría de producto selecciona su categoría base.");
            }

            if (errores.Count > 0) return new Resultado(null, errores);

            var categoria = new CategoriaArticulo
            {
                Nombre = nombre,
                Descripcion = string.IsNullOrWhiteSpace(comando.Descripcion) ? null : comando.Descripcion.Trim(),
                Tipo = comando.Tipo,
                CategoriaPadreId = comando.Tipo == ArticuloTipo.PRODUCTO ? comando.CategoriaPadreId : null,
                Activo = true
            };
            db.CategoriasArticulo.Add(categoria);
            await db.SaveChangesAsync(cancellationToken);

            return new Resultado(categoria.Id, []);
        }
    }
}
