using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;
using SistemaDDJ.Web.Modules.Inventario.Features.ImagenesProducto;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class ImagenesProductoTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private InventarioDbContext _db = null!;
    private string _raiz = string.Empty;

    public async Task InitializeAsync()
    {
        _db = bd.CrearContexto();
        await bd.LimpiarAsync();
        _raiz = Path.Combine(Path.GetTempPath(), $"ddj-img-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_raiz);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        if (Directory.Exists(_raiz)) Directory.Delete(_raiz, recursive: true);
    }

    [Fact]
    public async Task RegistrarCambiarYEliminarImagen_ActualizaArchivosYMetadatos()
    {
        var articuloId = await CrearProductoAsync();
        var almacen = CrearAlmacen();
        var registrar = new RegistrarImagenProducto.Handler(_db, almacen);
        var eliminar = new EliminarImagenProducto.Handler(_db, almacen);
        var consultar = new ConsultarImagenProducto.Handler(_db, almacen);

        var primera = await registrar.HandleAsync(new(articuloId, CrearPng(new Rgba32(255, 0, 0)), "foto1.png"));
        Assert.True(primera.Exitoso, string.Join(" | ", primera.Errores));
        Assert.Contains($"/inventario/imagenes/{articuloId}?v=", primera.Imagen!.Url);
        var archivoUno = await consultar.ObtenerArchivoAsync(articuloId);
        Assert.NotNull(archivoUno);
        Assert.Equal("image/png", archivoUno.ContentType);
        Assert.Equal(1, Directory.GetFiles(_raiz).Length);

        var segunda = await registrar.HandleAsync(new(articuloId, CrearPng(new Rgba32(0, 0, 255)), "foto2.png"));
        Assert.True(segunda.Exitoso, string.Join(" | ", segunda.Errores));
        Assert.NotEqual(primera.Imagen.Url, segunda.Imagen!.Url);
        Assert.Equal(1, await _db.ProductoImagenes.CountAsync(i => i.ArticuloId == articuloId && i.Activo));
        Assert.Equal(1, Directory.GetFiles(_raiz).Length);
        Assert.Equal("foto2.png", (await _db.ProductoImagenes.SingleAsync(i => i.Activo)).NombreOriginal);

        var borrado = await eliminar.HandleAsync(new(articuloId));
        Assert.True(borrado.Exitoso, string.Join(" | ", borrado.Errores));
        Assert.Equal(0, await _db.ProductoImagenes.CountAsync(i => i.ArticuloId == articuloId && i.Activo));
        Assert.Equal(0, Directory.GetFiles(_raiz).Length);
        Assert.Null(await consultar.ObtenerArchivoAsync(articuloId));
    }

    [Fact]
    public async Task RechazaArchivoQueNoEsImagenSinGuardarRegistros()
    {
        var articuloId = await CrearProductoAsync();
        var almacen = CrearAlmacen();
        var registrar = new RegistrarImagenProducto.Handler(_db, almacen);

        var resultado = await registrar.HandleAsync(new(articuloId, "esto no es una imagen"u8.ToArray(), "texto.png"));

        Assert.False(resultado.Exitoso);
        Assert.Equal(0, await _db.ProductoImagenes.CountAsync());
        Assert.Empty(Directory.GetFiles(_raiz));
    }

    private AlmacenLocalImagenesProducto CrearAlmacen()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ImageStorage:RootPath"] = _raiz })
            .Build();
        return new AlmacenLocalImagenesProducto(new EntornoPrueba(_raiz), configuracion);
    }

    private async Task<int> CrearProductoAsync()
    {
        var categoria = new CategoriaArticulo { Nombre = "Imágenes", Tipo = ArticuloTipo.PRODUCTO };
        _db.CategoriasArticulo.Add(categoria);
        await _db.SaveChangesAsync();

        var articulo = new Articulo
        {
            Codigo = $"IMG-{Guid.NewGuid():N}"[..12],
            Nombre = "Producto con imagen",
            Unidad = UnidadMedida.UNIDAD,
            CostoUnitario = 5m,
            CategoriaId = categoria.Id
        };
        _db.Articulos.Add(articulo);
        await _db.SaveChangesAsync();
        _db.Productos.Add(new Producto { ArticuloId = articulo.Id, Sku = $"SKU-{Guid.NewGuid():N}"[..12], PrecioVenta = 10m });
        await _db.SaveChangesAsync();
        return articulo.Id;
    }

    private static byte[] CrearPng(Rgba32 color)
    {
        using var imagen = new Image<Rgba32>(24, 24, color);
        using var memoria = new MemoryStream();
        imagen.SaveAsPng(memoria);
        return memoria.ToArray();
    }

    private sealed class EntornoPrueba(string contentRootPath) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "SistemaDDJ.Tests";
        public string WebRootPath { get; set; } = Path.Combine(contentRootPath, "wwwroot");
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
