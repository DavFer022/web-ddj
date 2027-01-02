using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Acceso.Data;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;

namespace SistemaDDJ.Web.Modules.Acceso.Features;

public sealed class AccesoPublicApi(AccesoDbContext db, IServiceProvider? servicios = null) : IAccesoPublicApi
{
    public Task<bool> EstaActivoAsync(int usuarioId, CancellationToken cancellationToken = default) =>
        db.Usuarios.AnyAsync(u => u.Id == usuarioId && u.Activo, cancellationToken);

    public Task<bool> TieneAlgunRolAsync(
        int usuarioId,
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default)
    {
        var nombres = roles.ToArray();
        return (from usuario in db.Usuarios
                join usuarioRol in db.UserRoles on usuario.Id equals usuarioRol.UserId
                join rol in db.Roles on usuarioRol.RoleId equals rol.Id
                where usuario.Id == usuarioId && usuario.Activo && nombres.Contains(rol.Name!)
                select usuario.Id)
            .AnyAsync(cancellationToken);
    }

    public async Task<UsuarioDto?> ObtenerUsuarioActualAsync(CancellationToken cancellationToken = default)
    {
        var principal = await ObtenerPrincipalAsync();
        if (principal is null || !int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            return null;
        }

        var usuario = await db.Usuarios.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id && u.Activo, cancellationToken);
        if (usuario is null) return null;

        var roles = await ObtenerRolesPorUsuarioAsync(id, cancellationToken);
        return new UsuarioDto(
            usuario.Id,
            usuario.Email ?? string.Empty,
            usuario.NombreVisible,
            usuario.Activo,
            roles.GetValueOrDefault(id, []));
    }

    public async Task<IReadOnlyList<UsuarioDto>> ListarUsuariosActivosAsync(
        CancellationToken cancellationToken = default)
    {
        var usuarios = await db.Usuarios.AsNoTracking()
            .Where(u => u.Activo)
            .OrderBy(u => u.NombreVisible)
            .ToListAsync(cancellationToken);
        var roles = await ObtenerRolesPorUsuarioAsync(cancellationToken);

        return usuarios.Select(u => new UsuarioDto(
            u.Id,
            u.Email ?? string.Empty,
            u.NombreVisible,
            u.Activo,
            roles.GetValueOrDefault(u.Id, [])))
            .ToList();
    }

    private async Task<ClaimsPrincipal?> ObtenerPrincipalAsync()
    {
        var stateProvider = servicios?.GetService<AuthenticationStateProvider>();
        if (stateProvider is not null)
        {
            var estado = await stateProvider.GetAuthenticationStateAsync();
            if (estado.User.Identity?.IsAuthenticated == true) return estado.User;
        }

        var httpContext = servicios?.GetService<IHttpContextAccessor>()?.HttpContext;
        return httpContext?.User.Identity?.IsAuthenticated == true ? httpContext.User : null;
    }

    private async Task<Dictionary<int, IReadOnlyList<string>>> ObtenerRolesPorUsuarioAsync(
        CancellationToken cancellationToken)
    {
        var asignaciones = await (from usuarioRol in db.UserRoles.AsNoTracking()
                                  join rol in db.Roles.AsNoTracking() on usuarioRol.RoleId equals rol.Id
                                  select new { usuarioRol.UserId, rol.Name })
            .ToListAsync(cancellationToken);

        return asignaciones
            .Where(a => a.Name is not null)
            .GroupBy(a => a.UserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(a => a.Name!).ToList());
    }

    private async Task<Dictionary<int, IReadOnlyList<string>>> ObtenerRolesPorUsuarioAsync(
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var nombres = await (from usuarioRol in db.UserRoles.AsNoTracking()
                             join rol in db.Roles.AsNoTracking() on usuarioRol.RoleId equals rol.Id
                             where usuarioRol.UserId == usuarioId && rol.Name != null
                             select rol.Name)
            .ToListAsync(cancellationToken);
        return new Dictionary<int, IReadOnlyList<string>> { [usuarioId] = nombres! };
    }
}
