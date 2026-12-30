using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Web.Modules.Inventario.Features.ImagenesProducto;

public sealed record ImagenProductoDto(int ArticuloId, string Url, string NombreOriginal, int Ancho, int Alto);

public sealed record ResultadoImagen(ImagenProductoDto? Imagen, IReadOnlyList<string> Errores)
{
    public bool Exitoso => Errores.Count == 0;
}

public static class RegistrarImagenProducto
{
    public sealed record Command(int ArticuloId, byte[] Contenido, string NombreOriginal, string? TextoAlt = null);

    public sealed class Handler(InventarioDbContext db, IAlmacenImagenesProducto almacen)
    {
        public async Task<ResultadoImagen> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var activo = await (from articulo in db.Articulos.AsNoTracking()
                                join producto in db.Productos.AsNoTracking()
                                    on articulo.Id equals producto.ArticuloId
                                where articulo.Id == comando.ArticuloId && articulo.Activo
                                select articulo.Id).AnyAsync(cancellationToken);
            if (!activo) return new ResultadoImagen(null, ["El producto no existe o está inactivo."]);

            ImagenProcesada procesada;
            try
            {
                procesada = almacen.Procesar(comando.Contenido);
            }
            catch (InvalidOperationException ex)
            {
                return new ResultadoImagen(null, [ex.Message]);
            }

            await using var transaccion = await db.Database.BeginTransactionAsync(cancellationToken);
            var anteriores = await db.ProductoImagenes
                .Where(i => i.ArticuloId == comando.ArticuloId && i.Activo)
                .ToListAsync(cancellationToken);

            var imagen = new ProductoImagen
            {
                ArticuloId = comando.ArticuloId,
                Clave = procesada.Clave,
                NombreOriginal = Path.GetFileName(comando.NombreOriginal ?? "imagen"),
                ContentType = procesada.ContentType,
                TamanoBytes = procesada.TamanoBytes,
                Ancho = procesada.Ancho,
                Alto = procesada.Alto,
                HashSha256 = procesada.HashSha256,
                TextoAlt = string.IsNullOrWhiteSpace(comando.TextoAlt) ? null : comando.TextoAlt.Trim(),
                Orden = 0,
                Activo = true,
                CreadoEn = DateTimeOffset.UtcNow
            };
            foreach (var anterior in anteriores) anterior.Activo = false;
            db.ProductoImagenes.Add(imagen);

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                almacen.Guardar(procesada);
                await transaccion.CommitAsync(cancellationToken);
            }
            catch
            {
                almacen.Eliminar(procesada.Clave);
                throw;
            }

            foreach (var anterior in anteriores) almacen.Eliminar(anterior.Clave);

            return new ResultadoImagen(
                new ImagenProductoDto(
                    imagen.ArticuloId,
                    UrlImagen(imagen),
                    imagen.NombreOriginal,
                    imagen.Ancho,
                    imagen.Alto), []);
        }

        internal static string UrlImagen(ProductoImagen imagen) =>
            $"/inventario/imagenes/{imagen.ArticuloId}?v={imagen.Id:N}";
    }
}

public static class EliminarImagenProducto
{
    public sealed record Command(int ArticuloId);

    public sealed class Handler(InventarioDbContext db, IAlmacenImagenesProducto almacen)
    {
        public async Task<ResultadoImagen> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var imagen = await db.ProductoImagenes
                .FirstOrDefaultAsync(i => i.ArticuloId == comando.ArticuloId && i.Activo, cancellationToken);
            if (imagen is null) return new ResultadoImagen(null, ["El producto no tiene imagen registrada."]);

            imagen.Activo = false;
            await db.SaveChangesAsync(cancellationToken);
            almacen.Eliminar(imagen.Clave);
            return new ResultadoImagen(null, []);
        }
    }
}

public static class ConsultarImagenProducto
{
    public sealed record ArchivoImagen(byte[] Contenido, string ContentType, string HashSha256);

    public sealed class Handler(InventarioDbContext db, IAlmacenImagenesProducto almacen)
    {
        public async Task<ArchivoImagen?> ObtenerArchivoAsync(int articuloId, CancellationToken cancellationToken = default)
        {
            var imagen = await db.ProductoImagenes.AsNoTracking()
                .FirstOrDefaultAsync(i => i.ArticuloId == articuloId && i.Activo, cancellationToken);
            if (imagen is null) return null;

            var contenido = almacen.Leer(imagen.Clave);
            return contenido is null
                ? null
                : new ArchivoImagen(contenido, imagen.ContentType, imagen.HashSha256);
        }

        public async Task<string?> ObtenerUrlAsync(int articuloId, CancellationToken cancellationToken = default)
        {
            var imagen = await db.ProductoImagenes.AsNoTracking()
                .FirstOrDefaultAsync(i => i.ArticuloId == articuloId && i.Activo, cancellationToken);
            return imagen is null ? null : RegistrarImagenProducto.Handler.UrlImagen(imagen);
        }
    }
}
