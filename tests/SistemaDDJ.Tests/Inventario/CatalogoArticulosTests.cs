using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;
using SistemaDDJ.Web.Modules.Inventario.Features.ActualizarArticulo;
using SistemaDDJ.Web.Modules.Inventario.Features.ActualizarCategoria;
using SistemaDDJ.Web.Modules.Inventario.Features.CambiarEstadoCategoria;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarArticulo;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarCategoria;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class CatalogoArticulosTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private InventarioDbContext _db = null!;

    public async Task InitializeAsync()
    {
        _db = bd.CrearContexto();
        await LimpiarAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public async Task RegistrarProducto_CreaArticuloYRegistroDeProducto()
    {
        var categoriaId = await CrearSubcategoriaProductoAsync("Accesorios", "Tazas");

        var resultado = await new RegistrarArticulo.Handler(_db).HandleAsync(ComandoProducto(categoriaId));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        await using var verificacion = bd.CrearContexto();
        var articulo = await verificacion.Articulos.SingleAsync();
        Assert.Equal(resultado.ArticuloId, articulo.Id);
        Assert.Equal("PRD-001", articulo.Codigo);
        Assert.Equal(UnidadMedida.UNIDAD, articulo.Unidad);
        var producto = await verificacion.Productos.SingleAsync();
        Assert.Equal(articulo.Id, producto.ArticuloId);
        Assert.Equal(12.00m, producto.PrecioVenta);
        Assert.Equal("TAZ-0001", producto.Sku);
        Assert.Empty(await verificacion.Insumos.ToListAsync());
    }

    [Fact]
    public async Task RegistrarProductoRopa_GeneraSkuConMarcaYTallaYGuardaComplementos()
    {
        var categoriaId = await CrearSubcategoriaProductoAsync("Ropa", "Brasier");
        var complementos = await CrearComplementosAsync("Jordan", "M", "Rojo", "Femenino");

        var resultado = await new RegistrarArticulo.Handler(_db).HandleAsync(ComandoProducto(categoriaId) with
        {
            MarcaId = complementos.MarcaId,
            TallaId = complementos.TallaId,
            ColorId = complementos.ColorId,
            GeneroId = complementos.GeneroId,
            Descripcion = "Brasier de algodón"
        });

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        await using var verificacion = bd.CrearContexto();
        var producto = await verificacion.Productos.SingleAsync();
        Assert.Equal("BRA-0001-JOR-M", producto.Sku);
        Assert.Equal("Brasier de algodón", producto.Descripcion);
        Assert.Equal(complementos.MarcaId, producto.MarcaId);
        Assert.Equal(complementos.TallaId, producto.TallaId);
        Assert.Equal(complementos.ColorId, producto.ColorId);
        Assert.Equal(complementos.GeneroId, producto.GeneroId);
    }

    [Fact]
    public async Task RegistrarProductoAccesorio_SinMarca_OmiteLaMarcaDelSku()
    {
        var categoriaId = await CrearSubcategoriaProductoAsync("Accesorios", "Correas");

        var resultado = await new RegistrarArticulo.Handler(_db).HandleAsync(ComandoProducto(categoriaId));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        var producto = await _db.Productos.SingleAsync();
        Assert.Equal("COR-0001", producto.Sku);
        Assert.Null(producto.MarcaId);
    }

    [Fact]
    public async Task RegistrarProductoRopa_SinTallaColorOGenero_Rechaza()
    {
        var categoriaId = await CrearSubcategoriaProductoAsync("Ropa", "Brasier");

        var resultado = await new RegistrarArticulo.Handler(_db).HandleAsync(ComandoProducto(categoriaId));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("Talla", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(resultado.Errores, e => e.Contains("Color", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(resultado.Errores, e => e.Contains("Género", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, await _db.Articulos.CountAsync());
    }

    [Fact]
    public async Task RegistrarProducto_ConCategoriaBase_RechazaPorFaltaSubcategoria()
    {
        var categoriaId = await CrearCategoriaAsync("Accesorios", ArticuloTipo.PRODUCTO);

        var resultado = await new RegistrarArticulo.Handler(_db).HandleAsync(ComandoProducto(categoriaId));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("subcategoría", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, await _db.Articulos.CountAsync());
    }

    [Fact]
    public async Task ActualizarArticulo_EditaProductoSinCambiarElSku()
    {
        var categoriaId = await CrearSubcategoriaProductoAsync("Accesorios", "Tazas");
        var registrado = await new RegistrarArticulo.Handler(_db).HandleAsync(ComandoProducto(categoriaId));
        Assert.True(registrado.Exitoso, string.Join(" | ", registrado.Errores));
        var marca = new MarcaProducto { Nombre = "Duralex" };
        _db.Marcas.Add(marca);
        await _db.SaveChangesAsync();

        var resultado = await new ActualizarArticulo.Handler(_db).HandleAsync(new ActualizarArticulo.Command(
            registrado.ArticuloId!.Value,
            Codigo: "PRD-100",
            Nombre: "Taza blanca 11 oz",
            Unidad: UnidadMedida.UNIDAD,
            CostoUnitario: 1.50m,
            CategoriaId: categoriaId,
            Tipo: ArticuloTipo.PRODUCTO,
            PrecioVenta: 5.00m,
            Descripcion: "Taza para sublimar",
            StockMinimo: 10m,
            MarcaId: marca.Id));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        await using var verificacion = bd.CrearContexto();
        var articulo = await verificacion.Articulos.SingleAsync();
        var producto = await verificacion.Productos.SingleAsync();
        Assert.Equal("PRD-100", articulo.Codigo);
        Assert.Equal("Taza blanca 11 oz", articulo.Nombre);
        Assert.Equal("TAZ-0001", producto.Sku);
        Assert.Equal(5.00m, producto.PrecioVenta);
        Assert.Equal("Taza para sublimar", producto.Descripcion);
        Assert.Equal(marca.Id, producto.MarcaId);
    }

    [Fact]
    public async Task ActualizarArticulo_RechazaCambiarElTipo()
    {
        var categoriaId = await CrearSubcategoriaProductoAsync("Accesorios", "Tazas");
        var registrado = await new RegistrarArticulo.Handler(_db).HandleAsync(ComandoProducto(categoriaId));
        Assert.True(registrado.Exitoso, string.Join(" | ", registrado.Errores));

        var resultado = await new ActualizarArticulo.Handler(_db).HandleAsync(new ActualizarArticulo.Command(
            registrado.ArticuloId!.Value,
            Codigo: "PRD-001",
            Nombre: "Franela blanca M",
            Unidad: UnidadMedida.UNIDAD,
            CostoUnitario: 4.50m,
            CategoriaId: categoriaId,
            Tipo: ArticuloTipo.INSUMO,
            Descripcion: "Descripción de insumo"));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("tipo", StringComparison.OrdinalIgnoreCase));
        Assert.Single(await _db.Productos.ToListAsync());
    }

    [Fact]
    public async Task RegistrarInsumo_CreaArticuloYRegistroDeInsumo_SinRegistroDeProducto()
    {
        var categoriaId = await CrearCategoriaAsync("Insumos DTF", ArticuloTipo.INSUMO);

        var resultado = await new RegistrarArticulo.Handler(_db).HandleAsync(ComandoInsumo(categoriaId));

        Assert.True(resultado.Exitoso);
        await using var verificacion = bd.CrearContexto();
        var articulo = await verificacion.Articulos.SingleAsync();
        var insumo = await verificacion.Insumos.SingleAsync();
        Assert.Equal("Película para transferencia DTF", insumo.Descripcion);
        Assert.Empty(await verificacion.Productos.ToListAsync());
    }

    [Fact]
    public async Task RegistrarProducto_RechazaPrecioDeVentaNoPositivo()
    {
        var categoriaId = await CrearSubcategoriaProductoAsync("Accesorios", "Tazas");
        var comando = ComandoProducto(categoriaId) with { PrecioVenta = 0m };

        var resultado = await new RegistrarArticulo.Handler(_db).HandleAsync(comando);

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("precio de venta"));
        Assert.Equal(0, await _db.Articulos.CountAsync());
    }

    [Fact]
    public async Task RegistrarProducto_GeneraSkuConsecutivosDeCuatroDigitos()
    {
        var categoriaId = await CrearSubcategoriaProductoAsync("Accesorios", "Tazas");
        var handler = new RegistrarArticulo.Handler(_db);

        var primero = await handler.HandleAsync(ComandoProducto(categoriaId));
        var segundo = await handler.HandleAsync(ComandoProducto(categoriaId) with { Codigo = "PRD-002" });

        Assert.True(primero.Exitoso, string.Join(" | ", primero.Errores));
        Assert.True(segundo.Exitoso, string.Join(" | ", segundo.Errores));
        var skus = await _db.Productos.Select(p => p.Sku).OrderBy(s => s).ToListAsync();
        Assert.Equal(["TAZ-0001", "TAZ-0002"], skus);
    }

    [Fact]
    public async Task RegistrarArticulo_RechazaCodigoDuplicado_SinDistinguirMayusculas()
    {
        var categoriaId = await CrearCategoriaAsync("Insumos DTF", ArticuloTipo.INSUMO);
        var handler = new RegistrarArticulo.Handler(_db);
        await handler.HandleAsync(ComandoInsumo(categoriaId));

        var resultado = await handler.HandleAsync(ComandoInsumo(categoriaId) with { Codigo = "ins-004" });

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("código"));
        Assert.Equal(1, await _db.Articulos.CountAsync());
    }

    [Fact]
    public async Task RegistrarArticulo_RechazaCategoriaInexistente()
    {
        var resultado = await new RegistrarArticulo.Handler(_db).HandleAsync(ComandoInsumo(categoriaId: 9999));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("categoría"));
        Assert.Equal(0, await _db.Articulos.CountAsync());
    }

    [Fact]
    public async Task RegistrarArticulo_RechazaCostoNegativo()
    {
        var categoriaId = await CrearCategoriaAsync("Insumos DTF", ArticuloTipo.INSUMO);

        var resultado = await new RegistrarArticulo.Handler(_db).HandleAsync(
            ComandoInsumo(categoriaId) with { CostoUnitario = -1m });

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("costo"));
    }

    [Fact]
    public async Task RegistrarInsumo_RechazaDescripcionVacia()
    {
        var categoriaId = await CrearCategoriaAsync("Insumos DTF", ArticuloTipo.INSUMO);

        var resultado = await new RegistrarArticulo.Handler(_db).HandleAsync(
            ComandoInsumo(categoriaId) with { Descripcion = "  " });

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("descripción"));
        Assert.Equal(0, await _db.Articulos.CountAsync());
    }

    [Fact]
    public async Task RegistrarCategoria_CreaSubcategoriaBajoBaseActiva()
    {
        var baseId = await CrearCategoriaAsync("Accesorios", ArticuloTipo.PRODUCTO);

        var resultado = await new RegistrarCategoria.Handler(_db).HandleAsync(
            new RegistrarCategoria.Command("Tazas", "Artículos sublimables", ArticuloTipo.PRODUCTO, baseId));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        var categoria = await _db.CategoriasArticulo.SingleAsync(c => c.Id == resultado.CategoriaId);
        Assert.Equal("Tazas", categoria.Nombre);
        Assert.Equal(ArticuloTipo.PRODUCTO, categoria.Tipo);
        Assert.Equal(baseId, categoria.CategoriaPadreId);
        Assert.True(categoria.Activo);
    }

    [Fact]
    public async Task RegistrarCategoria_ProductoSinBaseNiPadre_Rechaza()
    {
        var resultado = await new RegistrarCategoria.Handler(_db).HandleAsync(
            new RegistrarCategoria.Command("Tazas", "Artículos sublimables", ArticuloTipo.PRODUCTO));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("subcategoría", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, await _db.CategoriasArticulo.CountAsync());
    }

    [Fact]
    public async Task RegistrarCategoria_RechazaNombreDuplicado()
    {
        var handler = new RegistrarCategoria.Handler(_db);
        await handler.HandleAsync(new RegistrarCategoria.Command("Ropa", null, ArticuloTipo.PRODUCTO));

        var resultado = await handler.HandleAsync(new RegistrarCategoria.Command(" ropa ", null, ArticuloTipo.PRODUCTO));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("nombre"));
        Assert.Equal(1, await _db.CategoriasArticulo.CountAsync());
    }

    [Fact]
    public async Task ActualizarCategoria_ModificaNombreYDescripcion()
    {
        var categoriaId = await CrearCategoriaAsync("Ropa");

        var resultado = await new ActualizarCategoria.Handler(_db).HandleAsync(
            new ActualizarCategoria.Command(categoriaId, "Textiles", "Prendas para personalizar", ArticuloTipo.PRODUCTO));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        var categoria = await _db.CategoriasArticulo.SingleAsync();
        Assert.Equal("Textiles", categoria.Nombre);
        Assert.Equal("Prendas para personalizar", categoria.Descripcion);
    }

    [Fact]
    public async Task ActualizarCategoria_RechazaNombreDuplicado()
    {
        var categoriaId = await CrearCategoriaAsync("Ropa");
        await CrearCategoriaAsync("Tazas");

        var resultado = await new ActualizarCategoria.Handler(_db).HandleAsync(
            new ActualizarCategoria.Command(categoriaId, "Tazas", null, ArticuloTipo.PRODUCTO));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("nombre", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ActualizarCategoria_NoPermiteCambiarTipoSiTieneArticulos()
    {
        var categoriaId = await CrearSubcategoriaProductoAsync("Accesorios", "Tazas");
        var registrado = await new RegistrarArticulo.Handler(_db).HandleAsync(ComandoProducto(categoriaId));
        Assert.True(registrado.Exitoso, string.Join(" | ", registrado.Errores));

        var resultado = await new ActualizarCategoria.Handler(_db).HandleAsync(
            new ActualizarCategoria.Command(categoriaId, "Ropa", null, ArticuloTipo.INSUMO));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("artículos", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(ArticuloTipo.PRODUCTO,
            (await _db.CategoriasArticulo.SingleAsync(c => c.Id == categoriaId)).Tipo);
    }

    [Fact]
    public async Task CambiarEstadoCategoria_DesactivaSinEliminarLaCategoria()
    {
        var categoriaId = await CrearCategoriaAsync("Ropa");

        var resultado = await new CambiarEstadoCategoria.Handler(_db).HandleAsync(
            new CambiarEstadoCategoria.Command(categoriaId, Activa: false));

        Assert.True(resultado.Exitoso, string.Join(" | ", resultado.Errores));
        var categoria = await _db.CategoriasArticulo.SingleAsync();
        Assert.Equal(categoriaId, categoria.Id);
        Assert.False(categoria.Activo);
    }

    private async Task<int> CrearCategoriaAsync(string nombre, ArticuloTipo tipo = ArticuloTipo.PRODUCTO)
    {
        var categoria = new CategoriaArticulo { Nombre = nombre, Tipo = tipo };
        _db.CategoriasArticulo.Add(categoria);
        await _db.SaveChangesAsync();
        return categoria.Id;
    }

    private async Task<int> CrearSubcategoriaProductoAsync(string nombreBase, string nombreSubcategoria)
    {
        var baseId = await CrearCategoriaAsync(nombreBase, ArticuloTipo.PRODUCTO);
        var subcategoria = new CategoriaArticulo
        {
            Nombre = nombreSubcategoria,
            Tipo = ArticuloTipo.PRODUCTO,
            CategoriaPadreId = baseId
        };
        _db.CategoriasArticulo.Add(subcategoria);
        await _db.SaveChangesAsync();
        return subcategoria.Id;
    }

    private async Task<(int MarcaId, int TallaId, int ColorId, int GeneroId)> CrearComplementosAsync(
        string marca, string talla, string color, string genero)
    {
        var marcaProducto = new MarcaProducto { Nombre = marca };
        var tallaProducto = new TallaProducto { Nombre = talla };
        var colorProducto = new ColorProducto { Nombre = color };
        var generoProducto = new GeneroProducto { Nombre = genero };
        _db.Marcas.Add(marcaProducto);
        _db.Tallas.Add(tallaProducto);
        _db.Colores.Add(colorProducto);
        _db.Generos.Add(generoProducto);
        await _db.SaveChangesAsync();
        return (marcaProducto.Id, tallaProducto.Id, colorProducto.Id, generoProducto.Id);
    }

    private static RegistrarArticulo.Command ComandoProducto(int categoriaId) => new(
        Codigo: "PRD-001",
        Nombre: "Franela blanca M",
        Unidad: UnidadMedida.UNIDAD,
        CostoUnitario: 4.50m,
        CategoriaId: categoriaId,
        Tipo: ArticuloTipo.PRODUCTO,
        PrecioVenta: 12.00m);

    private static RegistrarArticulo.Command ComandoInsumo(int categoriaId) => new(
        Codigo: "INS-004",
        Nombre: "Película DTF A3",
        Unidad: UnidadMedida.HOJA,
        CostoUnitario: 1.20m,
        CategoriaId: categoriaId,
        Tipo: ArticuloTipo.INSUMO,
        Descripcion: "Película para transferencia DTF");

    private async Task LimpiarAsync() =>
        await _db.Database.ExecuteSqlRawAsync(
            "TRUNCATE inventario.detalle_movimiento_inventario, inventario.movimiento_inventario, inventario.insumo, " +
            "inventario.producto, inventario.articulo, inventario.categoria_articulo, " +
            "inventario.marca_producto, inventario.talla_producto, inventario.color_producto, inventario.genero_producto, " +
            "inventario.proveedor RESTART IDENTITY CASCADE");
}

[CollectionDefinition(Nombre, DisableParallelization = true)]
public sealed class ColeccionInventario : ICollectionFixture<BaseDatosPruebaInventario>
{
    public const string Nombre = "Base de datos de inventario";
}
