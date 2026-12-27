using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Web.Modules.Inventario.Features.ImportarHojaCalculo;

public static class ImportarHojaCalculo
{
    public sealed record Command(
        string NombreArchivo,
        IReadOnlyList<HojaLeida> Hojas,
        int RegistradoPorUsuarioId);

    public sealed record ErrorFila(string Hoja, int Fila, string Motivo);

    public sealed record Resultado(
        int Importados,
        int OmitidosPorDuplicado,
        decimal StockInicial,
        IReadOnlyList<ErrorFila> Errores,
        IReadOnlyList<string> HojasIgnoradas,
        IReadOnlyList<string> ErroresGenerales)
    {
        public bool Exitoso => ErroresGenerales.Count == 0 && Errores.Count == 0;
    }

    private sealed record EspecificacionHoja(
        string Nombre,
        string Base,
        string ColumnaNombre,
        string ColumnaMarca,
        bool EsRopa);

    private static readonly IReadOnlyList<EspecificacionHoja> HojasImportables =
    [
        new("Ropa", "Ropa", "TIPOPRENDA", "MARCA", true),
        new("Accesorios", "Accesorios", "SUBCATEGORIA", "MARCA", false),
        new("Higiene", "Higiene", "SUBCATEGORIA", "MARCAH", false)
    ];

    public sealed class Handler(InventarioDbContext db, IAccesoPublicApi acceso)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var erroresGenerales = new List<string>();
            var erroresFila = new List<ErrorFila>();
            var nombreArchivo = Limpiar(comando.NombreArchivo);
            if (nombreArchivo.Length == 0) nombreArchivo = "hoja-de-calculo.xlsx";

            if (!await acceso.EstaActivoAsync(comando.RegistradoPorUsuarioId, cancellationToken))
                erroresGenerales.Add("No hay un usuario activo para registrar el movimiento de stock inicial.");

            var bases = await db.CategoriasArticulo.AsNoTracking()
                .Where(c => c.Tipo == ArticuloTipo.PRODUCTO && c.CategoriaPadreId == null)
                .ToListAsync(cancellationToken);
            var basesPorNombre = bases.ToDictionary(c => NormalizarClave(c.Nombre));

            foreach (var especificacion in HojasImportables)
            {
                if (!basesPorNombre.ContainsKey(NormalizarClave(especificacion.Base)))
                    erroresGenerales.Add($"Falta la categoría base '{especificacion.Base}' en el catálogo.");
            }

            var hojasPorNombre = comando.Hojas
                .GroupBy(h => NormalizarClave(h.Nombre), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var columnasPorHoja = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var especificacion in HojasImportables)
            {
                if (!hojasPorNombre.TryGetValue(NormalizarClave(especificacion.Nombre), out var hoja))
                {
                    erroresGenerales.Add($"Falta la hoja '{especificacion.Nombre}' en el archivo.");
                    continue;
                }

                var (columnas, faltantes) = LocalizarEncabezados(hoja, especificacion);
                if (columnas is null)
                {
                    erroresGenerales.Add($"La hoja '{especificacion.Nombre}' no tiene los encabezados necesarios: " +
                                         string.Join(", ", faltantes) + ".");
                    continue;
                }

                columnasPorHoja[especificacion.Nombre] = columnas;
            }

            var ignoradas = comando.Hojas
                .Select(h => h.Nombre)
                .Where(n => !HojasImportables.Any(e => NormalizarClave(e.Nombre) == NormalizarClave(n)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (erroresGenerales.Count > 0)
                return new Resultado(0, 0, 0, erroresFila, ignoradas, erroresGenerales);

            await using var transaccion = await db.Database.BeginTransactionAsync(cancellationToken);

            var categorias = await db.CategoriasArticulo.ToListAsync(cancellationToken);
            var marcas = await db.Marcas.ToListAsync(cancellationToken);
            var tallas = await db.Tallas.ToListAsync(cancellationToken);
            var colores = await db.Colores.ToListAsync(cancellationToken);
            var generos = await db.Generos.ToListAsync(cancellationToken);

            var categoriasPorClave = categorias.ToDictionary(
                c => (BaseId: c.CategoriaPadreId ?? 0, Nombre: NormalizarClave(c.Nombre)));
            var marcasPorClave = marcas.ToDictionary(c => NormalizarClave(c.Nombre));
            var tallasPorClave = tallas.ToDictionary(c => NormalizarClave(c.Nombre));
            var coloresPorClave = colores.ToDictionary(c => NormalizarClave(c.Nombre));
            var generosPorClave = generos.ToDictionary(c => NormalizarClave(c.Nombre));

            var skuExistentes = new HashSet<string>(
                (await db.Articulos.AsNoTracking().Select(a => a.Codigo).ToListAsync(cancellationToken))
                    .Concat(await db.Productos.AsNoTracking().Select(p => p.Sku).ToListAsync(cancellationToken))
                    .Select(NormalizarClave),
                StringComparer.OrdinalIgnoreCase);

            var importados = 0;
            var duplicados = 0;
            var stockInicial = 0m;
            var lineasStock = new List<DetalleMovimientoInventario>();

            foreach (var especificacion in HojasImportables)
            {
                var hoja = hojasPorNombre[NormalizarClave(especificacion.Nombre)];
                var columnas = columnasPorHoja[especificacion.Nombre];
                var baseId = basesPorNombre[NormalizarClave(especificacion.Base)].Id;
                var filaEncabezado = hoja.Filas.First(f =>
                    f.Celdas.TryGetValue(columnas["SKU"], out var valor) && NormalizarClave(valor) == "SKU").Numero;

                foreach (var fila in hoja.Filas.Where(f => f.Numero > filaEncabezado))
                {
                    if (!fila.Celdas.TryGetValue(columnas["SKU"], out var sku)) continue;
                    sku = Limpiar(sku);
                    if (sku.Length == 0) continue;

                    var motivos = new List<string>();
                    if (sku.StartsWith('#') || sku.Length > 30)
                        motivos.Add("corregí el SKU (no puede tener error de fórmula ni superar 30 caracteres)");

                    var nombre = Obtener(fila, columnas, especificacion.ColumnaNombre);
                    if (nombre.Length == 0 || nombre.StartsWith('#') || nombre.Length > 150)
                        motivos.Add($"corregí '{ColumnaLegible(especificacion.ColumnaNombre)}' (obligatorio, sin errores y hasta 150 caracteres)");

                    var textoCosto = Obtener(fila, columnas, "COSTO");
                    var costoValor = 0m;
                    if (textoCosto.Length > 0 && (!LeerDecimal(textoCosto, out costoValor) || costoValor < 0))
                        motivos.Add("corregí 'Costo' (número mayor o igual a 0; vacío se toma como 0)");

                    var precio = LeerDecimal(Obtener(fila, columnas, "PRECIOVENTA"), out var precioValor);
                    if (!precio || precioValor <= 0)
                        motivos.Add("corregí 'Precio_Venta' (número mayor que 0)");

                    var stock = LeerDecimal(Obtener(fila, columnas, "STOCKACTUAL"), out var stockValor);
                    if (!stock || stockValor < 0)
                        motivos.Add("corregí 'Stock_Actual' (número mayor o igual a 0)");

                    var marcaNombre = Obtener(fila, columnas, especificacion.ColumnaMarca);
                    if (marcaNombre.Length > 100 || marcaNombre.StartsWith('#'))
                        motivos.Add("corregí 'Marca' (hasta 100 caracteres, sin errores)");

                    string? tallaNombre = null;
                    string? colorNombre = null;
                    string? generoNombre = null;
                    if (especificacion.EsRopa)
                    {
                        tallaNombre = Obtener(fila, columnas, "TALLA");
                        colorNombre = Obtener(fila, columnas, "COLOR");
                        generoNombre = NormalizarGenero(Obtener(fila, columnas, "GENERO"));

                        if (tallaNombre.Length == 0 || tallaNombre.Length > 30 || tallaNombre.StartsWith('#'))
                            motivos.Add("corregí 'Talla' (obligatoria para Ropa, hasta 30 caracteres)");
                        if (colorNombre.Length == 0 || colorNombre.Length > 100 || colorNombre.StartsWith('#'))
                            motivos.Add("corregí 'Color' (obligatorio para Ropa, hasta 100 caracteres)");
                        if (generoNombre.Length == 0 || generoNombre.Length > 100 || generoNombre.StartsWith('#'))
                            motivos.Add("corregí 'Genero' (obligatorio para Ropa; F=Femenino, M=Masculino, U=Unisex)");
                    }

                    if (motivos.Count > 0)
                    {
                        erroresFila.Add(new ErrorFila(especificacion.Nombre, fila.Numero, string.Join("; ", motivos)));
                        continue;
                    }

                    var claveSku = NormalizarClave(sku);
                    if (skuExistentes.Contains(claveSku))
                    {
                        duplicados++;
                        continue;
                    }

                    var subcategoria = ObtenerOCrearCategoria(categoriasPorClave, baseId, nombre);
                    var marca = ObtenerOCrearMarca(marcasPorClave, marcaNombre);
                    TallaProducto? talla = null;
                    ColorProducto? color = null;
                    GeneroProducto? genero = null;
                    if (especificacion.EsRopa)
                    {
                        talla = ObtenerOCrearTalla(tallasPorClave, tallaNombre!);
                        color = ObtenerOCrearColor(coloresPorClave, colorNombre!);
                        genero = ObtenerOCrearGenero(generosPorClave, generoNombre!);
                    }

                    await db.SaveChangesAsync(cancellationToken);

                    var articulo = new Articulo
                    {
                        Codigo = sku,
                        Nombre = nombre,
                        Unidad = UnidadMedida.UNIDAD,
                        CostoUnitario = costoValor,
                        CategoriaId = subcategoria.Id
                    };
                    db.Articulos.Add(articulo);
                    await db.SaveChangesAsync(cancellationToken);

                    db.Productos.Add(new Producto
                    {
                        ArticuloId = articulo.Id,
                        Sku = sku,
                        PrecioVenta = precioValor,
                        Descripcion = ObtenerDescripcion(fila, columnas),
                        MarcaId = marca?.Id,
                        TallaId = talla?.Id,
                        ColorId = color?.Id,
                        GeneroId = genero?.Id
                    });

                    if (stockValor > 0)
                    {
                        lineasStock.Add(new DetalleMovimientoInventario
                        {
                            ArticuloId = articulo.Id,
                            Cantidad = stockValor,
                            CostoUnitario = costoValor
                        });
                        stockInicial += stockValor;
                    }

                    skuExistentes.Add(claveSku);
                    importados++;
                }
            }

            if (lineasStock.Count > 0)
            {
                var movimiento = new MovimientoInventario
                {
                    TipoMovimiento = TipoMovimientoInventario.ENTRADA,
                    Motivo = MotivoMovimientoInventario.AJUSTE,
                    OcurridoEn = DateTimeOffset.UtcNow,
                    Referencia = Truncar("CARGA-MASIVA", 100),
                    Notas = Truncar($"Stock inicial importado desde {nombreArchivo}", 1000),
                    RegistradoPorUsuarioId = comando.RegistradoPorUsuarioId,
                    Detalles = lineasStock
                };
                db.MovimientosInventario.Add(movimiento);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);

            return new Resultado(importados, duplicados, stockInicial, erroresFila, ignoradas, erroresGenerales);
        }

        private static (Dictionary<string, string>? Columnas, List<string> Faltantes) LocalizarEncabezados(
            HojaLeida hoja, EspecificacionHoja especificacion)
        {
            var encabezado = hoja.Filas.FirstOrDefault(f =>
                f.Celdas.Values.Any(v => NormalizarClave(v) == "SKU"));
            if (encabezado is null) return (null, ["fila de encabezados con SKU"]);

            var columnas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (columna, valor) in encabezado.Celdas)
            {
                var clave = NormalizarClave(valor);
                if (clave.Length > 0) columnas[clave] = columna;
            }

            var requeridas = new List<string>
            {
                "SKU", especificacion.ColumnaNombre, "COSTO", "PRECIOVENTA", "STOCKACTUAL",
                especificacion.ColumnaMarca
            };
            if (especificacion.EsRopa) requeridas.AddRange(["TALLA", "COLOR", "GENERO"]);

            var faltantes = requeridas.Where(c => !columnas.ContainsKey(c)).ToList();
            return (faltantes.Count == 0 ? columnas : null, faltantes);
        }

        private static string Obtener(FilaHoja fila, Dictionary<string, string> columnas, string clave) =>
            fila.Celdas.TryGetValue(columnas[clave], out var valor) ? Limpiar(valor) : string.Empty;

        private static string? ObtenerDescripcion(FilaHoja fila, Dictionary<string, string> columnas)
        {
            if (!columnas.TryGetValue("DESCRIPCION", out var columna)) return null;
            var valor = fila.Celdas.TryGetValue(columna, out var texto) ? Limpiar(texto) : string.Empty;
            return valor.Length == 0 || valor.StartsWith('#') ? null : Truncar(valor, 500);
        }

        private CategoriaArticulo ObtenerOCrearCategoria(
            Dictionary<(int BaseId, string Nombre), CategoriaArticulo> categorias, int baseId, string nombre)
        {
            var clave = (baseId, NormalizarClave(nombre));
            if (categorias.TryGetValue(clave, out var existente))
            {
                if (!existente.Activo) existente.Activo = true;
                return existente;
            }

            var categoria = new CategoriaArticulo
            {
                Nombre = Truncar(nombre, 100),
                Tipo = ArticuloTipo.PRODUCTO,
                CategoriaPadreId = baseId
            };
            db.CategoriasArticulo.Add(categoria);
            categorias[clave] = categoria;
            return categoria;
        }

        private MarcaProducto? ObtenerOCrearMarca(Dictionary<string, MarcaProducto> indice, string nombre)
        {
            if (nombre.Length == 0) return null;
            var clave = NormalizarClave(nombre);
            if (indice.TryGetValue(clave, out var existente))
            {
                if (!existente.Activo) existente.Activo = true;
                return existente;
            }

            var marca = new MarcaProducto { Nombre = Truncar(nombre, 100) };
            db.Marcas.Add(marca);
            indice[clave] = marca;
            return marca;
        }

        private TallaProducto ObtenerOCrearTalla(Dictionary<string, TallaProducto> indice, string nombre)
        {
            var clave = NormalizarClave(nombre);
            if (indice.TryGetValue(clave, out var existente))
            {
                if (!existente.Activo) existente.Activo = true;
                return existente;
            }

            var talla = new TallaProducto { Nombre = Truncar(nombre, 30) };
            db.Tallas.Add(talla);
            indice[clave] = talla;
            return talla;
        }

        private ColorProducto ObtenerOCrearColor(Dictionary<string, ColorProducto> indice, string nombre)
        {
            var clave = NormalizarClave(nombre);
            if (indice.TryGetValue(clave, out var existente))
            {
                if (!existente.Activo) existente.Activo = true;
                return existente;
            }

            var color = new ColorProducto { Nombre = Truncar(nombre, 100) };
            db.Colores.Add(color);
            indice[clave] = color;
            return color;
        }

        private GeneroProducto ObtenerOCrearGenero(Dictionary<string, GeneroProducto> indice, string nombre)
        {
            var clave = NormalizarClave(nombre);
            if (indice.TryGetValue(clave, out var existente))
            {
                if (!existente.Activo) existente.Activo = true;
                return existente;
            }

            var genero = new GeneroProducto { Nombre = Truncar(nombre, 100) };
            db.Generos.Add(genero);
            indice[clave] = genero;
            return genero;
        }

        private static bool LeerDecimal(string texto, out decimal valor)
        {
            var limpio = texto.Replace(",", ".", StringComparison.Ordinal);
            return decimal.TryParse(limpio, NumberStyles.Number, CultureInfo.InvariantCulture, out valor);
        }

        private static string NormalizarGenero(string valor) => NormalizarClave(valor) switch
        {
            "F" => "Femenino",
            "M" => "Masculino",
            "U" => "Unisex",
            _ => valor
        };

        private static string Limpiar(string? valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return string.Empty;
            var sinReemplazo = valor.Replace('\uFFFD', ' ');
            return string.Join(' ', sinReemplazo.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim();
        }

        private static string NormalizarClave(string valor)
        {
            var normalizado = Limpiar(valor).Normalize(NormalizationForm.FormD);
            var constructor = new StringBuilder(normalizado.Length);
            foreach (var caracter in normalizado)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(caracter) == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(caracter)) constructor.Append(char.ToUpperInvariant(caracter));
            }
            return constructor.ToString();
        }

        private static string ColumnaLegible(string clave) => clave switch
        {
            "TIPOPRENDA" => "Tipo_Prenda",
            "SUBCATEGORIA" => "Sub_Categoria",
            _ => clave
        };

        private static string Truncar(string valor, int maximo) =>
            valor.Length <= maximo ? valor : valor[..maximo];
    }
}
