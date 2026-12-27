using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace SistemaDDJ.Web.Modules.Inventario.Features.ImagenesProducto;

public sealed record ImagenProcesada(
    byte[] Contenido,
    string Clave,
    string ContentType,
    long TamanoBytes,
    int Ancho,
    int Alto,
    string HashSha256);

public interface IAlmacenImagenesProducto
{
    ImagenProcesada Procesar(byte[] contenido);
    void Guardar(ImagenProcesada imagen);
    byte[]? Leer(string clave);
    void Eliminar(string clave);
}

// Fase 1 del análisis: archivos en una raíz configurada fuera de wwwroot, sin binarios en PostgreSQL.
public sealed class AlmacenLocalImagenesProducto(
    IWebHostEnvironment entorno,
    IConfiguration configuracion) : IAlmacenImagenesProducto
{
    public const long TamanoMaximoEntrada = 10 * 1024 * 1024;
    public const int LadoMaximo = 1600;

    private readonly string _raiz = ObtenerRaiz(entorno, configuracion);

    public ImagenProcesada Procesar(byte[] contenido)
    {
        if (contenido is null || contenido.Length == 0)
            throw new InvalidOperationException("El archivo de imagen está vacío.");
        if (contenido.Length > TamanoMaximoEntrada)
            throw new InvalidOperationException("La imagen no puede superar 10 MB.");

        ImageInfo formato;
        try
        {
            formato = Image.Identify(contenido)
                ?? throw new InvalidOperationException("El archivo no es una imagen válida.");
        }
        catch (Exception)
        {
            throw new InvalidOperationException("El archivo no es una imagen válida.");
        }

        var extension = formato.Metadata.DecodedImageFormat?.Name.ToLowerInvariant() switch
        {
            "jpeg" => "jpg",
            "png" => "png",
            "webp" => "webp",
            _ => throw new InvalidOperationException("Solo se admiten imágenes JPG, PNG o WebP.")
        };
        var contentType = extension switch
        {
            "jpg" => "image/jpeg",
            "png" => "image/png",
            _ => "image/webp"
        };

        using var imagen = Image.Load(contenido);
        if (imagen.Width > LadoMaximo || imagen.Height > LadoMaximo)
        {
            imagen.Mutate(ctx => ctx.Resize(new ResizeOptions
            {
                Size = new Size(LadoMaximo, LadoMaximo),
                Mode = ResizeMode.Max
            }));
        }

        using var salida = new MemoryStream();
        switch (extension)
        {
            case "jpg":
                imagen.SaveAsJpeg(salida, new JpegEncoder { Quality = 82 });
                break;
            case "png":
                imagen.SaveAsPng(salida, new PngEncoder { CompressionLevel = PngCompressionLevel.BestSpeed });
                break;
            default:
                imagen.SaveAsWebp(salida, new WebpEncoder { Quality = 85 });
                break;
        }

        var bytes = salida.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        return new ImagenProcesada(
            bytes,
            $"{Guid.NewGuid():N}.{extension}",
            contentType,
            bytes.Length,
            imagen.Width,
            imagen.Height,
            hash);
    }

    public void Guardar(ImagenProcesada imagen) =>
        File.WriteAllBytes(RutaSegura(imagen.Clave), imagen.Contenido);

    public byte[]? Leer(string clave)
    {
        var ruta = RutaSegura(clave);
        return File.Exists(ruta) ? File.ReadAllBytes(ruta) : null;
    }

    public void Eliminar(string clave)
    {
        var ruta = RutaSegura(clave);
        if (File.Exists(ruta)) File.Delete(ruta);
    }

    private string RutaSegura(string clave)
    {
        var nombre = Path.GetFileName(clave);
        if (string.IsNullOrWhiteSpace(nombre) || nombre != clave)
            throw new InvalidOperationException("Clave de imagen inválida.");
        var ruta = Path.GetFullPath(Path.Combine(_raiz, nombre));
        if (!ruta.StartsWith(_raiz + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Ruta de imagen fuera del directorio permitido.");
        return ruta;
    }

    private static string ObtenerRaiz(IWebHostEnvironment entorno, IConfiguration configuracion)
    {
        var configurada = configuracion["ImageStorage:RootPath"];
        var raiz = string.IsNullOrWhiteSpace(configurada)
            ? Path.Combine(entorno.ContentRootPath, "image-storage")
            : Path.IsPathRooted(configurada)
                ? configurada
                : Path.Combine(entorno.ContentRootPath, configurada);
        raiz = Path.GetFullPath(raiz);
        Directory.CreateDirectory(raiz);
        return raiz;
    }
}
