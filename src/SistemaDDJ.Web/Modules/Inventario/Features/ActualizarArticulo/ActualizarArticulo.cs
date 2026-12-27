using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Web.Modules.Inventario.Features.ActualizarArticulo;

public static class ActualizarArticulo
{
    public sealed record Command(
        int ArticuloId,
        string Codigo,
        string Nombre,
        UnidadMedida Unidad,
        decimal CostoUnitario,
        int CategoriaId,
        ArticuloTipo Tipo,
        decimal? PrecioVenta = null,
        string? Descripcion = null,
        decimal StockMinimo = 0,
        int? MarcaId = null,
        int? TallaId = null,
        int? ColorId = null,
        int? GeneroId = null);

    public sealed record Resultado(IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(InventarioDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var errores = new List<string>();
            var codigo = comando.Codigo.Trim().ToUpperInvariant();
            var nombre = comando.Nombre.Trim();

            var articulo = await db.Articulos
                .FirstOrDefaultAsync(a => a.Id == comando.ArticuloId, cancellationToken);
            if (articulo is null) return new Resultado(["El artículo no existe."]);

            var producto = await db.Productos
                .FirstOrDefaultAsync(p => p.ArticuloId == comando.ArticuloId, cancellationToken);
            var insumo = await db.Insumos
                .FirstOrDefaultAsync(i => i.ArticuloId == comando.ArticuloId, cancellationToken);
            var tipoActual = producto is not null
                ? ArticuloTipo.PRODUCTO
                : insumo is not null ? ArticuloTipo.INSUMO : (ArticuloTipo?)null;
            if (tipoActual is null || tipoActual != comando.Tipo)
                errores.Add("No se puede cambiar el tipo de un artículo guardado.");

            if (codigo.Length is 0 or > 30) errores.Add("El código es obligatorio y puede tener hasta 30 caracteres.");
            if (nombre.Length is 0) errores.Add("El nombre es obligatorio.");
            if (comando.CostoUnitario < 0) errores.Add("El costo unitario no puede ser negativo.");
            if (comando.StockMinimo < 0) errores.Add("El stock mínimo no puede ser negativo.");

            if (codigo.Length > 0 && await db.Articulos.AnyAsync(
                    a => a.Id != comando.ArticuloId && a.Codigo == codigo, cancellationToken))
            {
                errores.Add("Ya existe un artículo con ese código.");
            }

            var categoria = await db.CategoriasArticulo.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == comando.CategoriaId, cancellationToken);
            CategoriaArticulo? categoriaBase = null;
            if (categoria is null || !categoria.Activo)
            {
                errores.Add("La categoría no existe o está inactiva.");
            }
            else
            {
                if (categoria.Tipo != comando.Tipo)
                    errores.Add("La categoría seleccionada no corresponde al tipo de artículo.");

                if (categoria.CategoriaPadreId.HasValue)
                {
                    categoriaBase = await db.CategoriasArticulo.AsNoTracking()
                        .FirstOrDefaultAsync(c => c.Id == categoria.CategoriaPadreId.Value, cancellationToken);
                }
            }

            if (comando.MarcaId.HasValue)
            {
                var marca = await db.Marcas.AsNoTracking().FirstOrDefaultAsync(m => m.Id == comando.MarcaId.Value, cancellationToken);
                if (marca is null || !marca.Activo) errores.Add("La marca no existe o está inactiva.");
            }
            if (comando.TallaId.HasValue)
            {
                var talla = await db.Tallas.AsNoTracking().FirstOrDefaultAsync(t => t.Id == comando.TallaId.Value, cancellationToken);
                if (talla is null || !talla.Activo) errores.Add("La talla no existe o está inactiva.");
            }
            if (comando.ColorId.HasValue)
            {
                var color = await db.Colores.AsNoTracking().FirstOrDefaultAsync(c => c.Id == comando.ColorId.Value, cancellationToken);
                if (color is null || !color.Activo) errores.Add("El color no existe o está inactivo.");
            }
            if (comando.GeneroId.HasValue)
            {
                var genero = await db.Generos.AsNoTracking().FirstOrDefaultAsync(g => g.Id == comando.GeneroId.Value, cancellationToken);
                if (genero is null || !genero.Activo) errores.Add("El género no existe o está inactivo.");
            }

            switch (comando.Tipo)
            {
                case ArticuloTipo.PRODUCTO:
                    if (comando.PrecioVenta is not > 0) errores.Add("El precio de venta debe ser mayor que 0.");
                    if (categoria is not null && categoria.Activo)
                    {
                        if (!categoria.CategoriaPadreId.HasValue)
                        {
                            errores.Add("Selecciona una subcategoría de producto.");
                        }
                        else if (categoriaBase is null || !categoriaBase.Activo
                                 || categoriaBase.Tipo != ArticuloTipo.PRODUCTO || categoriaBase.CategoriaPadreId.HasValue)
                        {
                            errores.Add("La categoría base de la subcategoría no es válida.");
                        }
                        else if (NormalizarComparable(categoriaBase.Nombre) == "ROPA")
                        {
                            if (comando.TallaId is null) errores.Add("La talla es obligatoria para productos de Ropa.");
                            if (comando.ColorId is null) errores.Add("El color es obligatorio para productos de Ropa.");
                            if (comando.GeneroId is null) errores.Add("El género es obligatorio para productos de Ropa.");
                        }
                        else if (comando.TallaId.HasValue || comando.ColorId.HasValue || comando.GeneroId.HasValue)
                        {
                            errores.Add("La talla, el color y el género solo aplican a productos de Ropa.");
                        }
                    }
                    break;

                case ArticuloTipo.INSUMO:
                    if (string.IsNullOrWhiteSpace(comando.Descripcion)) errores.Add("La descripción del insumo es obligatoria.");
                    if (categoria?.CategoriaPadreId.HasValue == true)
                        errores.Add("Las categorías de insumo no admiten subcategorías.");
                    break;
            }

            if (errores.Count > 0) return new Resultado(errores);

            articulo.Codigo = codigo;
            articulo.Nombre = nombre;
            articulo.Unidad = comando.Unidad;
            articulo.CostoUnitario = comando.CostoUnitario;
            articulo.StockMinimo = comando.StockMinimo;
            articulo.CategoriaId = comando.CategoriaId;

            if (producto is not null)
            {
                producto.PrecioVenta = comando.PrecioVenta!.Value;
                producto.Descripcion = string.IsNullOrWhiteSpace(comando.Descripcion) ? null : comando.Descripcion.Trim();
                producto.MarcaId = comando.MarcaId;
                producto.TallaId = comando.TallaId;
                producto.ColorId = comando.ColorId;
                producto.GeneroId = comando.GeneroId;
            }
            else
            {
                insumo!.Descripcion = comando.Descripcion!.Trim();
            }

            await db.SaveChangesAsync(cancellationToken);
            return new Resultado([]);
        }

        private static string NormalizarComparable(string valor)
        {
            var normalizado = valor.Trim().Normalize(NormalizationForm.FormD);
            var constructor = new StringBuilder();
            foreach (var caracter in normalizado)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(caracter) == UnicodeCategory.NonSpacingMark) continue;
                constructor.Append(char.ToUpperInvariant(caracter));
            }
            return constructor.ToString();
        }
    }
}
