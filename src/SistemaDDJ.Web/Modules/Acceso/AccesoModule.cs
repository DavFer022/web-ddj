using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SistemaDDJ.Web.Infrastructure.Persistence;
using SistemaDDJ.Web.Modules.Acceso.Data;
using SistemaDDJ.Web.Modules.Acceso.Entities;
using SistemaDDJ.Web.Modules.Acceso.Features;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;

namespace SistemaDDJ.Web.Modules.Acceso;

public static class AccesoModule
{
    public static IServiceCollection AddAccesoModule(this IServiceCollection services, string connectionString)
    {
        services.AddModuleDbContext<AccesoDbContext>(connectionString, AccesoDbContext.Schema);

        services.AddIdentityCore<Usuario>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.SignIn.RequireConfirmedAccount = false;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.Lockout.MaxFailedAccessAttempts = 5;
        })
        .AddRoles<Rol>()
        .AddEntityFrameworkStores<AccesoDbContext>()
        .AddSignInManager()
        .AddDefaultTokenProviders()
        .AddClaimsPrincipalFactory<ClaimsPrincipalFactoryAcceso>();

        services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddIdentityCookies();

        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/login";
            options.AccessDeniedPath = "/login";
            options.Events.OnValidatePrincipal = async context =>
            {
                var idText = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(idText, out var id))
                {
                    context.RejectPrincipal();
                    return;
                }

                using var scope = context.HttpContext.RequestServices.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
                var usuario = await userManager.FindByIdAsync(id.ToString());
                if (usuario is null || !usuario.Activo)
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                }
            };
        });

        services.AddAuthorizationBuilder()
            .AddPolicy(PoliticasAcceso.Admin, policy => policy.RequireRole(RolesAcceso.Admin))
            .AddPolicy(PoliticasAcceso.Operador, policy =>
                policy.RequireRole(RolesAcceso.Admin, RolesAcceso.Trabajador));

        services.AddHttpContextAccessor();
        services.AddCascadingAuthenticationState();
        services.AddScoped<IAccesoPublicApi, AccesoPublicApi>();
        services.AddScoped<Features.GestionarUsuarios.Handler>();
        services.AddScoped<Features.ConfigurarPrimerAdmin.Handler>();

        return services;
    }
}
