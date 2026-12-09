using SistemaDDJ.Web.Modules.Inventario.Features.GenerarQrProducto;

namespace SistemaDDJ.Tests.Inventario;

public sealed class GeneradorQrProductoTests
{
    [Fact]
    public void CrearContenido_DevuelveDatosDelProductoComoTextoEnFormatoTabular()
    {
        var contenido = GeneradorQrProducto.CrearContenido(
            "Bolso de prueba", "QR-PRODUCTO", "SKU-QR-001", 15.75m);

        Assert.Contains("Campo | Valor", contenido);
        Assert.Contains("Nombre | Bolso de prueba", contenido);
        Assert.Contains("Código | QR-PRODUCTO", contenido);
        Assert.Contains("SKU | SKU-QR-001", contenido);
        Assert.Contains("Precio (USD) | $15.75", contenido);
    }

    [Fact]
    public void CrearImagenPng_DevuelveUnaImagenPngValida()
    {
        var imagen = GeneradorQrProducto.CrearImagenPng("Sistema DD&J | QR test");

        Assert.Equal([137, 80, 78, 71, 13, 10, 26, 10], imagen.Take(8));
        Assert.True(imagen.Length > 100);
    }
}
