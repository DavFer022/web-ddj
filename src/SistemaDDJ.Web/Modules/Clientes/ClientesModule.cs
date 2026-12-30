using SistemaDDJ.Web.Infrastructure.Persistence;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Features;
using SistemaDDJ.Web.Modules.Clientes.Features.ActualizarBeneficio;
using SistemaDDJ.Web.Modules.Clientes.Features.ActualizarCliente;
using SistemaDDJ.Web.Modules.Clientes.Features.BuscarClientes;
using SistemaDDJ.Web.Modules.Clientes.Features.CambiarEstadoBeneficio;
using SistemaDDJ.Web.Modules.Clientes.Features.CambiarEstadoCliente;
using SistemaDDJ.Web.Modules.Clientes.Features.ConsultarFichaCliente;
using SistemaDDJ.Web.Modules.Clientes.Features.ListarBeneficios;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarBeneficio;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarCliente;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarMovimientoCuenta;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarMovimientoFidelidad;
using SistemaDDJ.Web.Modules.Clientes.PublicApi;

namespace SistemaDDJ.Web.Modules.Clientes;

public static class ClientesModule
{
    public static IServiceCollection AddClientesModule(this IServiceCollection services, string connectionString) =>
        services
            .AddModuleDbContext<ClientesDbContext>(connectionString, ClientesDbContext.Schema)
            .AddScoped<IClientesPublicApi, ClientesPublicApi>()
            .AddScoped<RegistrarCliente.Handler>()
            .AddScoped<ActualizarCliente.Handler>()
            .AddScoped<CambiarEstadoCliente.Handler>()
            .AddScoped<BuscarClientes.Handler>()
            .AddScoped<ConsultarFichaCliente.Handler>()
            .AddScoped<RegistrarMovimientoCuenta.Handler>()
            .AddScoped<RegistrarBeneficio.Handler>()
            .AddScoped<ActualizarBeneficio.Handler>()
            .AddScoped<CambiarEstadoBeneficio.Handler>()
            .AddScoped<ListarBeneficios.Handler>()
            .AddScoped<RegistrarMovimientoFidelidad.Handler>();
}
