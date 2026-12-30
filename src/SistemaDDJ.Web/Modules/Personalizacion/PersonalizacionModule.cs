using SistemaDDJ.Web.Infrastructure.Persistence;
using SistemaDDJ.Web.Modules.Personalizacion.Data;
using SistemaDDJ.Web.Modules.Personalizacion.Features;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ActualizarOrdenServicio;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ActualizarTecnica;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CambiarEstadoOrdenServicio;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CambiarEstadoTecnica;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CancelarOrdenServicio;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ConsultarCalendarioPedidos;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ConsultarOrdenesServicio;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ConsultarTrazabilidadInsumosOrden;
using SistemaDDJ.Web.Modules.Personalizacion.Features.CrearOrdenServicio;
using SistemaDDJ.Web.Modules.Personalizacion.Features.ListarTecnicas;
using SistemaDDJ.Web.Modules.Personalizacion.Features.RegistrarTecnica;
using SistemaDDJ.Web.Modules.Personalizacion.PublicApi;

namespace SistemaDDJ.Web.Modules.Personalizacion;

public static class PersonalizacionModule
{
    public static IServiceCollection AddPersonalizacionModule(this IServiceCollection services, string connectionString) =>
        services
            .AddModuleDbContext<PersonalizacionDbContext>(connectionString, PersonalizacionDbContext.Schema)
            .AddScoped<IPersonalizacionPublicApi, PersonalizacionPublicApi>()
            .AddScoped<RegistrarTecnica.Handler>()
            .AddScoped<ActualizarTecnica.Handler>()
            .AddScoped<CambiarEstadoTecnica.Handler>()
            .AddScoped<ListarTecnicas.Handler>()
            .AddScoped<CrearOrdenServicio.Handler>()
            .AddScoped<ActualizarOrdenServicio.Handler>()
            .AddScoped<CambiarEstadoOrdenServicio.Handler>()
            .AddScoped<ConsultarOrdenesServicio.Handler>()
            .AddScoped<ConsultarCalendarioPedidos.Handler>()
            .AddScoped<ConsultarTrazabilidadInsumosOrden.Handler>()
            .AddScoped<CancelarOrdenServicio.Handler>();
}
