using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using SistemaDDJ.Web.Modules.Acceso.Entities;

namespace SistemaDDJ.Web.Modules.Acceso.Features;

public sealed class ClaimsPrincipalFactoryAcceso(
    UserManager<Usuario> userManager,
    RoleManager<Rol> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<Usuario, Rol>(userManager, roleManager, options)
{
    public const string NombreVisibleClaim = "nombre_visible";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Usuario user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (!string.IsNullOrWhiteSpace(user.NombreVisible))
        {
            identity.AddClaim(new Claim(NombreVisibleClaim, user.NombreVisible));
        }

        return identity;
    }
}
