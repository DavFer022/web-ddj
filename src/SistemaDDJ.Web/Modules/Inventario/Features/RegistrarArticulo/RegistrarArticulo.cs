using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Web.Modules.Inventario.Features.RegistrarArticulo;

public static class RegistrarArticulo
{
    public sealed record Command(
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

    public sealed record Resultado(int? ArticuloId, IReadOnlyList<string> Errores)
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

            if (codigo.Length is 0 or > 30) errores.Add("El código es obligatorio y puede tener hasta 30 caracteres.");
            if (nombre.Length is 0) errores.Add("El nombre es obligatorio.");
            if (comando.CostoUnitario < 0) errores.Add("El costo unitario no puede ser negativo.");
            if (comando.StockMinimo < 0) errores.Add("El stock mínimo no puede ser negativo.");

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

            if (codigo.Length > 0 && await db.Articulos.AnyAsync(a => a.Codigo == codigo, cancellationToken))
            {
                errores.Add("Ya existe un artículo con ese código.");
            }

            MarcaProducto? marca = null;
            if (comando.MarcaId.HasValue)
            {
                marca = await db.Marcas.AsNoTracking().FirstOrDefaultAsync(m => m.Id == comando.MarcaId.Value, cancellationToken);
                if (marca is null || !marca.Activo) errores.Add("La marca no existe o está inactiva.");
            }

            TallaProducto? talla = null;
            if (comando.TallaId.HasValue)
            {
                talla = await db.Tallas.AsNoTracking().FirstOrDefaultAsync(t => t.Id == comando.TallaId.Value, cancellationToken);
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
            var esRopa = false;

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
                        else
                        {
                            esRopa = NormalizarComparable(categoriaBase.Nombre) == "ROPA";
                            if (esRopa)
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
                    }
                    break;

                case ArticuloTipo.INSUMO:
                    if (string.IsNullOrWhiteSpace(comando.Descripcion)) errores.Add("La descripción del insumo es obligatoria.");
                    if (categoria?.CategoriaPadreId.HasValue == true)
                        errores.Add("Las categorías de insumo no admiten subcategorías.");
                    break;
            }

            if (errores.Count > 0) return new Resultado(null, errores);

            await using var transaccion = await db.Database.BeginTransactionAsync(cancellationToken);

            var articulo = new Articulo
            {
                Codigo = codigo,
                Nombre = nombre,
                Unidad = comando.Unidad,
                CostoUnitario = comando.CostoUnitario,
                StockMinimo = comando.StockMinimo,
                CategoriaId = comando.CategoriaId
            };
            db.Articulos.Add(articulo);
            await db.SaveChangesAsync(cancellationToken);

            if (comando.Tipo == ArticuloTipo.PRODUCTO)
            {
                var sku = await GenerarSkuAsync(categoria!.Nombre, marca?.Nombre, esRopa ? talla?.Nombre : null, cancellationToken);
                db.Productos.Add(new Producto
                {
                    ArticuloId = articulo.Id,
                    Sku = sku,
                    PrecioVenta = comando.PrecioVenta!.Value,
                    Descripcion = string.IsNullOrWhiteSpace(comando.Descripcion) ? null : comando.Descripcion.Trim(),
                    MarcaId = comando.MarcaId,
                    TallaId = comando.TallaId,
                    ColorId = comando.ColorId,
                    GeneroId = comando.GeneroId
                });
            }
            else
            {
                db.Insumos.Add(new Insumo { ArticuloId = articulo.Id, Descripcion = comando.Descripcion!.Trim() });
            }
            await db.SaveChangesAsync(cancellationToken);

            await transaccion.CommitAsync(cancellationToken);
            return new Resultado(articulo.Id, []);
        }

        private async Task<string> GenerarSkuAsync(
            string nombreSubcategoria, string? marca, string? talla, CancellationToken cancellationToken)
        {
            var prefijo = SegmentoAlfanumerico(nombreSubcategoria, 3);
            if (prefijo.Length == 0) prefijo = "GEN";

            var existentes = await db.Productos.AsNoTracking()
                .Where(p => p.Sku.StartsWith(prefijo + "-"))
                .Select(p => p.Sku)
                .ToListAsync(cancellationToken);
            var maximo = 0;
            foreach (var sku in existentes)
            {
                var partes = sku.Split('-');
                if (partes.Length >= 2 && int.TryParse(partes[1], out var consecutivo))
                    maximo = Math.Max(maximo, consecutivo);
            }

            var segmentos = new List<string> { prefijo, (maximo + 1).ToString("D4") };
            var marcaSegmento = SegmentoAlfanumerico(marca, 3);
            if (marcaSegmento.Length > 0) segmentos.Add(marcaSegmento);
            var tallaSegmento = SegmentoAlfanumerico(talla, 10);
            if (tallaSegmento.Length > 0) segmentos.Add(tallaSegmento);
            return string.Join("-", segmentos);
        }

        private static string SegmentoAlfanumerico(string? valor, int maximo)
        {
            if (string.IsNullOrWhiteSpace(valor)) return string.Empty;

            var normalizado = valor.Trim().Normalize(NormalizationForm.FormD);
            var constructor = new StringBuilder();
            foreach (var caracter in normalizado)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(caracter) == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(caracter)) constructor.Append(char.ToUpperInvariant(caracter));
                if (constructor.Length >= maximo) break;
            }
            return constructor.ToString();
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
