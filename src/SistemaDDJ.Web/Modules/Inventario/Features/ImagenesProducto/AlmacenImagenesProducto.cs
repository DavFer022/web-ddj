using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using SkiaSharp;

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

    private static readonly SKSamplingOptions Muestreo = new(SKCubicResampler.Mitchell);

    private readonly string _raiz = ObtenerRaiz(entorno, configuracion);

    public ImagenProcesada Procesar(byte[] contenido)
    {
        if (contenido is null || contenido.Length == 0)
            throw new InvalidOperationException("El archivo de imagen está vacío.");
        if (contenido.Length > TamanoMaximoEntrada)
            throw new InvalidOperationException("La imagen no puede superar 10 MB.");

        var extension = DetectarExtension(contenido);
        var contentType = extension switch
        {
            "jpg" => "image/jpeg",
            "png" => "image/png",
            _ => "image/webp"
        };

        SKBitmap? decodificada;
        try
        {
            decodificada = SKBitmap.Decode(contenido);
        }
        catch (Exception)
        {
            throw new InvalidOperationException("El archivo no es una imagen válida.");
        }
        if (decodificada is null)
            throw new InvalidOperationException("El archivo no es una imagen válida.");

        using var imagen = decodificada;
        SKBitmap? redimensionada = null;
        try
        {
            var resultado = imagen;
            if (imagen.Width > LadoMaximo || imagen.Height > LadoMaximo)
            {
                var escala = Math.Min((double)LadoMaximo / imagen.Width, (double)LadoMaximo / imagen.Height);
                var ancho = Math.Max(1, (int)Math.Round(imagen.Width * escala));
                var alto = Math.Max(1, (int)Math.Round(imagen.Height * escala));
                redimensionada = imagen.Resize(
                    new SKImageInfo(ancho, alto, SKColorType.Rgba8888, SKAlphaType.Unpremul),
                    Muestreo) ?? throw new InvalidOperationException("No se pudo redimensionar la imagen.");
                resultado = redimensionada;
            }

            var formato = extension switch
            {
                "jpg" => SKEncodedImageFormat.Jpeg,
                "png" => SKEncodedImageFormat.Png,
                _ => SKEncodedImageFormat.Webp
            };
            var calidad = extension == "jpg" ? 82 : extension == "webp" ? 85 : 100;

            using var imagenSkia = SKImage.FromBitmap(resultado);
            using var datos = imagenSkia.Encode(formato, calidad)
                ?? throw new InvalidOperationException("No se pudo codificar la imagen.");
            var bytes = datos.ToArray();
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            return new ImagenProcesada(
                bytes,
                $"{Guid.NewGuid():N}.{extension}",
                contentType,
                bytes.Length,
                resultado.Width,
                resultado.Height,
                hash);
        }
        finally
        {
            redimensionada?.Dispose();
        }
    }

    // Validación por magic bytes: solo JPG, PNG y WebP, sin depender de la extensión del nombre.
    private static string DetectarExtension(byte[] contenido)
    {
        if (contenido.Length >= 3 &&
            contenido[0] == 0xFF && contenido[1] == 0xD8 && contenido[2] == 0xFF)
            return "jpg";

        if (contenido.Length >= 8 &&
            contenido[0] == 0x89 && contenido[1] == 0x50 && contenido[2] == 0x4E && contenido[3] == 0x47 &&
            contenido[4] == 0x0D && contenido[5] == 0x0A && contenido[6] == 0x1A && contenido[7] == 0x0A)
            return "png";

        if (contenido.Length >= 12 &&
            contenido.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
            contenido.AsSpan(8, 4).SequenceEqual("WEBP"u8))
            return "webp";

        throw new InvalidOperationException("Solo se admiten imágenes JPG, PNG o WebP.");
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
