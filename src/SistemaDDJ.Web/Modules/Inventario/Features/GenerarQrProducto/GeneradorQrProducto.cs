using System.Globalization;
using QRCoder;

namespace SistemaDDJ.Web.Modules.Inventario.Features.GenerarQrProducto;

public static class GeneradorQrProducto
{
    private static readonly CultureInfo CulturaUsd = CultureInfo.GetCultureInfo("en-US");

    public static string CrearContenido(string nombre, string codigo, string sku, decimal precioVenta) =>
        string.Join('\n',
        [
            "Sistema DD&J | Producto",
            "Campo | Valor",
            $"Nombre | {LimpiarCampo(nombre)}",
            $"Código | {LimpiarCampo(codigo)}",
            $"SKU | {LimpiarCampo(sku)}",
            $"Precio (USD) | {precioVenta.ToString("C2", CulturaUsd)}"
        ]);

    public static byte[] CrearImagenPng(string contenido)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contenido);

        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode(contenido, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(datos).GetGraphic(pixelsPerModule: 8, drawQuietZones: true);
    }

    private static string LimpiarCampo(string valor) =>
        string.Join(' ', valor.Replace('|', '/').Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            .Trim();
}
