using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SistemaDDJ.Web.Modules.Acceso.Entities;

namespace SistemaDDJ.Tests.Infrastructure;

// Middleware solo para pruebas: emite la cookie real de Identity para un usuario de la base aislada,
// sin exponer ningún endpoint de autenticación en la aplicación de producción.
public static class PruebasSignInMiddleware
{
    public static void Usar(IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/__test-signin", out var resto))
            {
                if (int.TryParse(resto.Value?.Trim('/'), out var usuarioId))
                {
                    using var scope = app.ApplicationServices.CreateScope();
                    var signInManager = scope.ServiceProvider.GetRequiredService<SignInManager<Usuario>>();
                    var usuario = await signInManager.UserManager.FindByIdAsync(usuarioId.ToString());
                    if (usuario is null || !usuario.Activo)
                    {
                        context.Response.StatusCode = StatusCodes.Status400BadRequest;
                        return;
                    }

                    await signInManager.SignInAsync(usuario, isPersistent: false);
                    context.Response.StatusCode = StatusCodes.Status200OK;
                    return;
                }
            }
            else if (context.Request.Path == "/__test-signout")
            {
                using var scope = app.ApplicationServices.CreateScope();
                var signInManager = scope.ServiceProvider.GetRequiredService<SignInManager<Usuario>>();
                await signInManager.SignOutAsync();
                context.Response.StatusCode = StatusCodes.Status200OK;
                return;
            }

            await next();
        });
}

public sealed class PruebasSignInStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            PruebasSignInMiddleware.Usar(app);
            next(app);
        };
}
