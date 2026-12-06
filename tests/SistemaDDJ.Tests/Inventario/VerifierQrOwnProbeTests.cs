using SistemaDDJ.Web.Modules.Inventario.Features.GenerarQrProducto;

namespace SistemaDDJ.Tests.Inventario;

public sealed class VerifierQrOwnProbeTests
{
    [Fact]
    public void CrearContenido_DevuelveTablaDeTextoPlanoConCamposDelimitadosSeguros()
    {
        var contenido = GeneradorQrProducto.CrearContenido(
            "Bolso | Verde\nEdición", "QR|42", "SKU\n9", 15.75m);

        Assert.Equal(
            "Sistema DD&J | Producto\nCampo | Valor\nNombre | Bolso / Verde Edición\nCódigo | QR/42\nSKU | SKU 9\nPrecio (USD) | $15.75",
            contenido);
    }

    [Fact]
    public void CrearImagenPng_EmiteFirmaPng()
    {
        var imagen = GeneradorQrProducto.CrearImagenPng("Sistema DD&J | Producto");

        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, imagen[..8]);
        Assert.True(imagen.Length > 100);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CrearImagenPng_RechazaContenidoVacio(string contenido) =>
        Assert.Throws<ArgumentException>(() => GeneradorQrProducto.CrearImagenPng(contenido));
}
