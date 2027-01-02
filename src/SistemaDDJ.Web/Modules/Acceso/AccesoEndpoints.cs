using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SistemaDDJ.Web.Modules.Acceso.Entities;

namespace SistemaDDJ.Web.Modules.Acceso;

public static class AccesoEndpoints
{
    public const string ErrorGenerico = "Correo o contraseña incorrectos, o la cuenta está inactiva.";

    public static IEndpointRouteBuilder MapAccesoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/acceso/login", async (
            HttpContext context,
            [FromForm] string correo,
            [FromForm] string contrasena,
            SignInManager<Usuario> signInManager,
            UserManager<Usuario> userManager,
            IAntiforgery antiforgery,
            [FromForm] string? recordarme = null,
            [FromForm] string? returnUrl = null) =>
        {
            await antiforgery.ValidateRequestAsync(context);

            var persistente = recordarme is "on" or "true" or "1";
            var usuario = string.IsNullOrWhiteSpace(correo)
                ? null
                : await userManager.FindByEmailAsync(correo.Trim());
            if (usuario is null || !usuario.Activo)
            {
                return Results.Redirect("/login?error=1");
            }

            var resultado = await signInManager.CheckPasswordSignInAsync(
                usuario, contrasena ?? string.Empty, lockoutOnFailure: true);
            if (!resultado.Succeeded)
            {
                return Results.Redirect("/login?error=1");
            }

            await signInManager.SignInAsync(usuario, isPersistent: persistente);
            var destino = !string.IsNullOrWhiteSpace(returnUrl)
                          && returnUrl.StartsWith('/')
                          && !returnUrl.StartsWith("//")
                ? returnUrl
                : "/";
            return Results.Redirect(destino);
        });

        endpoints.MapPost("/acceso/logout", async (
            HttpContext context,
            SignInManager<Usuario> signInManager,
            IAntiforgery antiforgery) =>
        {
            await antiforgery.ValidateRequestAsync(context);
            await signInManager.SignOutAsync();
            return Results.Redirect("/login");
        });

        return endpoints;
    }
}
