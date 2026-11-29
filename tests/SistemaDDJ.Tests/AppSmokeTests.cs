using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Components;

namespace SistemaDDJ.Tests;

[Collection(ColeccionInventario.Nombre)]
public sealed class AppSmokeTests(BaseDatosPruebaInventario bd)
{
    [Fact]
    public async Task HomePage_ReturnsApplicationShell()
    {
        await using var factory = CrearFactory();

        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/");

        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("Sistema DD", html);
    }

    [Fact]
    public async Task InventarioPage_ReturnsCatalogForm()
    {
        await using var factory = CrearFactory();

        using var client = factory.CreateClient();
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
    [InlineData("/login", "Acceso al sistema")]
    public async Task MudPages_ReturnApplicationShell(string path, string marker)
    {
        await using var factory = CrearFactory();

        using var client = factory.CreateClient();
        using var response = await client.GetAsync(path);

        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("mud-layout", html);
        Assert.Contains(marker, html);
    }

    private WebApplicationFactory<App> CrearFactory() => new TestApplicationFactory(bd.CadenaConexion);

    private sealed class TestApplicationFactory(string connectionString) : WebApplicationFactory<App>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureHostConfiguration(configuration =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = connectionString
                }));

            return base.CreateHost(builder);
        }
    }
}
