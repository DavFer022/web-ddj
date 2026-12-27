using SistemaDDJ.Web.Infrastructure.Persistence;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Features;
using SistemaDDJ.Web.Modules.Inventario.Features.ActualizarArticulo;
using SistemaDDJ.Web.Modules.Inventario.Features.ActualizarCategoria;
using SistemaDDJ.Web.Modules.Inventario.Features.ActualizarProveedor;
using SistemaDDJ.Web.Modules.Inventario.Features.CambiarEstadoCategoria;
using SistemaDDJ.Web.Modules.Inventario.Features.ComplementosProducto;
using SistemaDDJ.Web.Modules.Inventario.Features.CambiarEstadoProveedor;
using SistemaDDJ.Web.Modules.Inventario.Features.ConsultarDashboardInventario;
using SistemaDDJ.Web.Modules.Inventario.Features.ConsultarReporteCompras;
using SistemaDDJ.Web.Modules.Inventario.Features.ImagenesProducto;
using SistemaDDJ.Web.Modules.Inventario.Features.ImportarHojaCalculo;
using SistemaDDJ.Web.Modules.Inventario.Features.ListarProveedores;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarAjusteOMerma;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarArticulo;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarCategoria;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarCompraProveedor;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarConsumoInsumos;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarProveedor;
using SistemaDDJ.Web.Modules.Inventario.Features.RegistrarVentaProductos;
using SistemaDDJ.Web.Modules.Inventario.PublicApi;

namespace SistemaDDJ.Web.Modules.Inventario;

public static class InventarioModule
{
    public static IServiceCollection AddInventarioModule(this IServiceCollection services, string connectionString) =>
        services
            .AddModuleDbContext<InventarioDbContext>(connectionString, InventarioDbContext.Schema)
            .AddScoped<IInventarioPublicApi, InventarioPublicApi>()
            .AddScoped<ActualizarCategoria.Handler>()
            .AddScoped<CambiarEstadoCategoria.Handler>()
            .AddScoped<RegistrarArticulo.Handler>()
            .AddScoped<ActualizarArticulo.Handler>()
            .AddScoped<ListarComplementosProducto.Handler>()
            .AddScoped<RegistrarComplementoProducto.Handler>()
            .AddScoped<ActualizarComplementoProducto.Handler>()
            .AddScoped<CambiarEstadoComplementoProducto.Handler>()
            .AddScoped<RegistrarCategoria.Handler>()
            .AddScoped<RegistrarProveedor.Handler>()
            .AddScoped<ActualizarProveedor.Handler>()
            .AddScoped<CambiarEstadoProveedor.Handler>()
            .AddScoped<ListarProveedores.Handler>()
            .AddScoped<ConsultarDashboardInventario.Handler>()
            .AddScoped<ConsultarReporteCompras.Handler>()
            .AddScoped<RegistrarCompraProveedor.Handler>()
            .AddScoped<RegistrarVentaProductos.Handler>()
            .AddScoped<RegistrarConsumoInsumos.Handler>()
            .AddScoped<RegistrarAjusteOMerma.Handler>()
            .AddSingleton<IAlmacenImagenesProducto, AlmacenLocalImagenesProducto>()
            .AddScoped<RegistrarImagenProducto.Handler>()
            .AddScoped<EliminarImagenProducto.Handler>()
            .AddScoped<ConsultarImagenProducto.Handler>()
            .AddScoped<ImportarHojaCalculo.Handler>();
}
