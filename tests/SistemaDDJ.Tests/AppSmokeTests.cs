using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Components;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Tests;

[Collection(ColeccionInventario.Nombre)]
public sealed class AppSmokeTests(BaseDatosPruebaInventario bd)
{
    [Fact]
    public async Task HomePage_ReturnsApplicationShell()
    {
        await using var factory = CrearFactory();

        using var client = await ClienteAutenticadoAsync(factory);
        using var response = await client.GetAsync("/");

        if (!response.IsSuccessStatusCode)
        {
            throw new Xunit.Sdk.XunitException(
                $"HTTP {(int)response.StatusCode}: " + await response.Content.ReadAsStringAsync());
        }
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("Sistema DD", html);
    }

    [Fact]
    public async Task InventarioPage_ReturnsCatalogForm()
    {
        await using var factory = CrearFactory();

        using var client = await ClienteAutenticadoAsync(factory);
        using var response = await client.GetAsync("/inventario");

        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("Resumen de existencias y catálogo", html);
    }

    [Theory]
    [InlineData("/inventario/catalogo", "Catálogo de inventario")]
    [InlineData("/inventario/proveedores", "Proveedores")]
    [InlineData("/inventario/compras", "Compra a proveedor")]
    [InlineData("/inventario/ventas", "Venta de productos")]
    [InlineData("/inventario/consumos", "Consumo de insumos")]
    [InlineData("/inventario/ajustes", "Ajustes y mermas")]
    [InlineData("/personalizacion", "Calendario de pedidos")]
    [InlineData("/personalizacion/ordenes", "Órdenes de servicio")]
    [InlineData("/personalizacion/tecnicas", "Técnicas de personalización")]
    [InlineData("/clientes", "Clientes")]
    [InlineData("/clientes/beneficios", "Beneficios y puntos")]
    [InlineData("/login", "Acceso al sistema")]
    public async Task MudPages_ReturnApplicationShell(string path, string marker)
    {
        await using var factory = CrearFactory();

        using var client = await ClienteAutenticadoAsync(factory);
        using var response = await client.GetAsync(path);

        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("mud-layout", html);
        Assert.Contains(marker, html);
    }

    [Fact]
    public async Task ReporteCompras_IncluyeAmbosDiasYTotalizaSoloLasComprasDelRango()
    {
        await bd.LimpiarAsync();
        var usuarioId = await bd.CrearUsuarioAsync();
        await using var db = bd.CrearContexto();
        var proveedor = new Proveedor { RazonSocial = "Proveedor del reporte" };
        var categoria = new CategoriaArticulo { Nombre = "Textiles", Tipo = ArticuloTipo.PRODUCTO };
        var categoriaInsumo = new CategoriaArticulo { Nombre = "Materiales", Tipo = ArticuloTipo.INSUMO };
        db.AddRange(proveedor, categoria, categoriaInsumo);
        await db.SaveChangesAsync();
        var articulo = new Articulo { Codigo = "P101", Nombre = "Camiseta", CategoriaId = categoria.Id };
        var insumo = new Articulo { Codigo = "I101", Nombre = "Tinta", CategoriaId = categoriaInsumo.Id };
        db.Articulos.AddRange(articulo, insumo);
        await db.SaveChangesAsync();

        db.MovimientosInventario.AddRange(
            Movimiento("FAC-PRIMERA", 10, 0, articulo.Id, 10m),
            Movimiento("FAC-ULTIMA", 12, 23, insumo.Id, 3.25m),
            Movimiento("FAC-ANTES", 9, 23, articulo.Id, 20m),
            Movimiento("FAC-DESPUES", 13, 0, insumo.Id, 30m),
            Movimiento("AJUSTE-NO-INCLUIR", 11, 12, articulo.Id, 40m, MotivoMovimientoInventario.AJUSTE));
        await db.SaveChangesAsync();

        await using var factory = CrearFactory();
        using var cliente = await ClienteAutenticadoAsync(factory);
        var listado = await cliente.GetStringAsync("/inventario/compras");
        Assert.Contains("href=\"/inventario/compras/reporte\"", listado);

        var html = await cliente.GetStringAsync("/inventario/compras/reporte?desde=2026-07-10&hasta=2026-07-12");

        Assert.Contains("Reporte de compras", html);
        Assert.Contains("Imprimir / guardar PDF", html);
        Assert.Contains("FAC-PRIMERA", html);
        Assert.Contains("FAC-ULTIMA", html);
        Assert.Contains("Proveedor del reporte", html);
        Assert.Contains("Camiseta", html);
        Assert.Contains("Tinta", html);
        Assert.Contains("$26.50", html);
        Assert.DoesNotContain("FAC-ANTES", html);
        Assert.DoesNotContain("FAC-DESPUES", html);
        Assert.DoesNotContain("AJUSTE-NO-INCLUIR", html);

        MovimientoInventario Movimiento(string referencia, int dia, int hora, int articuloId, decimal costo,
            MotivoMovimientoInventario motivo = MotivoMovimientoInventario.COMPRA) => new()
        {
            Referencia = referencia,
            OcurridoEn = new DateTime(2026, 7, dia, hora, 0, 0, DateTimeKind.Local).ToUniversalTime(),
            RegistradoPorUsuarioId = usuarioId,
            ProveedorId = motivo == MotivoMovimientoInventario.COMPRA ? proveedor.Id : null,
            TipoMovimiento = TipoMovimientoInventario.ENTRADA,
            Motivo = motivo,
            Notas = motivo == MotivoMovimientoInventario.AJUSTE ? "Corrección de stock" : null,
            Detalles = [new DetalleMovimientoInventario { ArticuloId = articuloId, Cantidad = 2m, CostoUnitario = costo }]
        };
    }

    [Fact]
    public async Task ReporteCompras_IncluyeLimitesYCalculaConCostosHistoricos()
    {
        await bd.LimpiarAsync();
        var usuarioId = await bd.CrearUsuarioAsync();
        await using var db = bd.CrearContexto();
        var proveedor = new Proveedor { RazonSocial = "Proveedor probe" };
        var productoCat = new CategoriaArticulo { Nombre = "Productos probe", Tipo = ArticuloTipo.PRODUCTO };
        var insumoCat = new CategoriaArticulo { Nombre = "Insumos probe", Tipo = ArticuloTipo.INSUMO };
        db.AddRange(proveedor, productoCat, insumoCat);
        await db.SaveChangesAsync();

        var producto = new Articulo
            { Codigo = "P-PROBE", Nombre = "Producto", CategoriaId = productoCat.Id, CostoUnitario = 100m };
        var insumo = new Articulo
            { Codigo = "I-PROBE", Nombre = "Insumo", CategoriaId = insumoCat.Id, CostoUnitario = 50m };
        db.Articulos.AddRange(producto, insumo);
        await db.SaveChangesAsync();

        db.MovimientosInventario.AddRange(
            Compra("FAC-INICIO", 10, 0, producto.Id, 3m, 2.50m),
            Compra("FAC-FIN", 12, 23, insumo.Id, 4m, 6m),
            Compra("FAC-ANTES", 9, 23, producto.Id, 1m, 1m),
            Compra("FAC-DESPUES", 13, 0, insumo.Id, 1m, 1m));
        await db.SaveChangesAsync();

        await using var factory = CrearFactory();
        using var cliente = await ClienteAutenticadoAsync(factory);
        var html = await cliente.GetStringAsync(
            "/inventario/compras/reporte?desde=2026-07-10&hasta=2026-07-12");

        Assert.Contains("FAC-INICIO", html);
        Assert.Contains("FAC-FIN", html);
        Assert.DoesNotContain("FAC-ANTES", html);
        Assert.DoesNotContain("FAC-DESPUES", html);
        Assert.Contains("$2.50", html);
        Assert.Contains("$6.00", html);
        Assert.Contains("$31.50", html);

        MovimientoInventario Compra(string referencia, int dia, int hora, int articuloId,
            decimal cantidad, decimal costo) => new()
        {
            Referencia = referencia,
            OcurridoEn = new DateTime(2026, 7, dia, hora, 0, 0, DateTimeKind.Local).ToUniversalTime(),
            RegistradoPorUsuarioId = usuarioId,
            ProveedorId = proveedor.Id,
            TipoMovimiento = TipoMovimientoInventario.ENTRADA,
            Motivo = MotivoMovimientoInventario.COMPRA,
            Detalles = [new DetalleMovimientoInventario
                { ArticuloId = articuloId, Cantidad = cantidad, CostoUnitario = costo }]
        };
    }

    [Theory]
    [InlineData("desde=2026-07-12&hasta=2026-07-10", "La fecha inicial no puede ser posterior a la final.")]
    [InlineData("desde=inv%C3%A1lida&hasta=2026-07-12", "Selecciona dos fechas válidas.")]
    [InlineData("desde=2099-12-01&hasta=2099-12-01", "No hay compras en el rango seleccionado.")]
    public async Task ReporteCompras_NoOfreceImpresionSinResultados(string filtro, string mensaje)
    {
        await using var factory = CrearFactory();
        using var cliente = await ClienteAutenticadoAsync(factory);
        var html = await cliente.GetStringAsync($"/inventario/compras/reporte?{filtro}");

        Assert.Contains(mensaje, System.Net.WebUtility.HtmlDecode(html));
        Assert.DoesNotContain("Imprimir / guardar PDF", html);
    }

    [Fact]
    public async Task ProductosQr_MuestraSoloProductosActivosYNoNavegaAlAbrirLaEtiqueta()
    {
        await bd.LimpiarAsync();
        await using var db = bd.CrearContexto();
        var categoria = new CategoriaArticulo { Nombre = "Productos QR", Tipo = ArticuloTipo.PRODUCTO };
        var categoriaInsumo = new CategoriaArticulo { Nombre = "Insumos QR", Tipo = ArticuloTipo.INSUMO };
        db.CategoriasArticulo.AddRange(categoria, categoriaInsumo);
        await db.SaveChangesAsync();

        var producto = new Articulo
        {
            Codigo = "QR-PRODUCTO",
            Nombre = "Bolso de prueba",
            Unidad = UnidadMedida.UNIDAD,
            CostoUnitario = 5m,
            CategoriaId = categoria.Id
        };
        var productoInactivo = new Articulo
        {
            Codigo = "QR-INACTIVO",
            Nombre = "Producto inactivo",
            Unidad = UnidadMedida.UNIDAD,
            CostoUnitario = 5m,
            Activo = false,
            CategoriaId = categoria.Id
        };
        var insumo = new Articulo
        {
            Codigo = "QR-INSUMO",
            Nombre = "Insumo no vendible",
            Unidad = UnidadMedida.UNIDAD,
            CostoUnitario = 1m,
            CategoriaId = categoriaInsumo.Id
        };
        db.Articulos.AddRange(producto, productoInactivo, insumo);
        await db.SaveChangesAsync();
        db.Productos.AddRange(
            new Producto { ArticuloId = producto.Id, Sku = "SKU-QR-001", PrecioVenta = 15.75m },
            new Producto { ArticuloId = productoInactivo.Id, Sku = "SKU-QR-002", PrecioVenta = 18m });
        await db.SaveChangesAsync();

        await using var factory = CrearFactory();
        using var cliente = await ClienteAutenticadoAsync(factory);
        var listadoResponse = await cliente.GetAsync("/inventario/productos/qr");
        listadoResponse.EnsureSuccessStatusCode();
        var listado = await listadoResponse.Content.ReadAsStringAsync();
        Assert.Contains("Bolso de prueba", listado);
        Assert.Contains("SKU-QR-001", listado);
        Assert.Contains("Ver etiqueta", listado);
        Assert.DoesNotContain($"/inventario/productos/{producto.Id}/qr", listado);
        Assert.DoesNotContain("SKU-QR-002", listado);
        Assert.DoesNotContain("Insumo no vendible", listado);

        var etiquetaAnterior = await cliente.GetAsync($"/inventario/productos/{producto.Id}/qr");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, etiquetaAnterior.StatusCode);
    }

    private async Task<HttpClient> ClienteAutenticadoAsync(WebApplicationFactory<App> factory)
    {
        var cliente = factory.CreateClient();
        var usuarioId = await bd.CrearUsuarioAsync();
        using var respuesta = await cliente.GetAsync($"/__test-signin/{usuarioId}");
        if (!respuesta.IsSuccessStatusCode)
        {
            throw new Xunit.Sdk.XunitException(
                $"Signin HTTP {(int)respuesta.StatusCode}: " + await respuesta.Content.ReadAsStringAsync());
        }
        return cliente;
    }

    private WebApplicationFactory<App> CrearFactory() => new TestApplicationFactory(bd.CadenaConexion);

    private sealed class TestApplicationFactory(string connectionString) : WebApplicationFactory<App>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.ConfigureHostConfiguration(configuration =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = connectionString
                }));

            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureTestServices(servicios =>
                servicios.AddSingleton<IStartupFilter, PruebasSignInStartupFilter>());
        }
    }
}
