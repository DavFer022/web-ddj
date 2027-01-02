using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Acceso.Data;
using SistemaDDJ.Web.Modules.Acceso.Entities;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;

namespace SistemaDDJ.Web.Modules.Acceso.Features.GestionarUsuarios;

public sealed record UsuarioGestionDto(
    int Id,
    string Correo,
    string NombreVisible,
    bool Activo,
    IReadOnlyList<string> Roles);

public sealed record ComandoCrearUsuario(
    string Correo,
    string NombreVisible,
    string Contrasena,
    IReadOnlyCollection<string> Roles);

public sealed record ResultadoGestion(bool Exito, IReadOnlyList<string> Errores)
{
    public static ResultadoGestion Ok() => new(true, []);
    public static ResultadoGestion Fallo(string error) => new(false, [error]);
    public static ResultadoGestion Fallo(IEnumerable<string> errores) => new(false, errores.ToList());
}

public sealed class Handler(UserManager<Usuario> userManager, AccesoDbContext db)
{
    private static readonly string[] RolesValidos = [RolesAcceso.Admin, RolesAcceso.Trabajador];

    public async Task<IReadOnlyList<UsuarioGestionDto>> ListarAsync(CancellationToken cancellationToken = default)
    {
        var usuarios = await db.Usuarios.AsNoTracking()
            .OrderBy(u => u.NombreVisible)
            .ToListAsync(cancellationToken);
        var roles = await (from asignacion in db.UserRoles.AsNoTracking()
                           join rol in db.Roles.AsNoTracking() on asignacion.RoleId equals rol.Id
                           where rol.Name != null
                           select new { asignacion.UserId, rol.Name })
            .ToListAsync(cancellationToken);

        return usuarios.Select(u => new UsuarioGestionDto(
                u.Id,
                u.Email ?? string.Empty,
                u.NombreVisible,
                u.Activo,
                roles.Where(r => r.UserId == u.Id).Select(r => r.Name!).ToList()))
            .ToList();
    }

    public async Task<ResultadoGestion> CrearAsync(
        ComandoCrearUsuario comando,
        CancellationToken cancellationToken = default)
    {
        var correo = comando.Correo.Trim();
        var nombre = comando.NombreVisible.Trim();
        if (string.IsNullOrWhiteSpace(correo) || string.IsNullOrWhiteSpace(nombre))
        {
            return ResultadoGestion.Fallo("El correo y el nombre visible son obligatorios.");
        }

        if (await userManager.FindByEmailAsync(correo) is not null)
        {
            return ResultadoGestion.Fallo("Ya existe un usuario con ese correo.");
        }

        var roles = comando.Roles.Where(r => RolesValidos.Contains(r)).Distinct().ToArray();
        if (roles.Length == 0)
        {
            return ResultadoGestion.Fallo("Asigna al menos un rol válido.");
        }

        var usuario = new Usuario
        {
            UserName = correo,
            Email = correo,
            NombreVisible = nombre,
            Activo = true,
            CreadoEn = DateTimeOffset.UtcNow
        };

        var creacion = await userManager.CreateAsync(usuario, comando.Contrasena);
        if (!creacion.Succeeded)
        {
            return ResultadoGestion.Fallo(TraducirErrores(creacion.Errors));
        }

        var asignacion = await userManager.AddToRolesAsync(usuario, roles);
        if (!asignacion.Succeeded)
        {
            return ResultadoGestion.Fallo(TraducirErrores(asignacion.Errors));
        }

        return ResultadoGestion.Ok();
    }

    public async Task<ResultadoGestion> ActualizarAsync(
        int usuarioId,
        string nombreVisible,
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken = default)
    {
        var usuario = await userManager.FindByIdAsync(usuarioId.ToString());
        if (usuario is null) return ResultadoGestion.Fallo("No se encontró el usuario.");

        var nombre = nombreVisible.Trim();
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return ResultadoGestion.Fallo("El nombre visible es obligatorio.");
        }

        var rolesNuevos = roles.Where(r => RolesValidos.Contains(r)).Distinct().ToArray();
        if (rolesNuevos.Length == 0)
        {
            return ResultadoGestion.Fallo("Asigna al menos un rol válido.");
        }

        var rolesActuales = await userManager.GetRolesAsync(usuario);
        if (rolesActuales.Contains(RolesAcceso.Admin)
            && !rolesNuevos.Contains(RolesAcceso.Admin)
            && await EsUltimoAdminActivoAsync(usuario, cancellationToken))
        {
            return ResultadoGestion.Fallo("No se puede quitar el rol Admin al último administrador activo.");
        }

        usuario.NombreVisible = nombre;
        var actualizacion = await userManager.UpdateAsync(usuario);
        if (!actualizacion.Succeeded) return ResultadoGestion.Fallo(TraducirErrores(actualizacion.Errors));

        var aQuitar = rolesActuales.Except(rolesNuevos).ToArray();
        var aAgregar = rolesNuevos.Except(rolesActuales).ToArray();
        if (aQuitar.Length > 0)
        {
            var resultado = await userManager.RemoveFromRolesAsync(usuario, aQuitar);
            if (!resultado.Succeeded) return ResultadoGestion.Fallo(TraducirErrores(resultado.Errors));
        }

        if (aAgregar.Length > 0)
        {
            var resultado = await userManager.AddToRolesAsync(usuario, aAgregar);
            if (!resultado.Succeeded) return ResultadoGestion.Fallo(TraducirErrores(resultado.Errors));
        }

        return ResultadoGestion.Ok();
    }

    public async Task<ResultadoGestion> CambiarEstadoAsync(
        int usuarioId,
        bool activo,
        CancellationToken cancellationToken = default)
    {
        var usuario = await userManager.FindByIdAsync(usuarioId.ToString());
        if (usuario is null) return ResultadoGestion.Fallo("No se encontró el usuario.");

        if (!activo
            && usuario.Activo
            && await userManager.IsInRoleAsync(usuario, RolesAcceso.Admin)
            && await EsUltimoAdminActivoAsync(usuario, cancellationToken))
        {
            return ResultadoGestion.Fallo("No se puede desactivar al último administrador activo.");
        }

        usuario.Activo = activo;
        var resultado = await userManager.UpdateAsync(usuario);
        return resultado.Succeeded
            ? ResultadoGestion.Ok()
            : ResultadoGestion.Fallo(TraducirErrores(resultado.Errors));
    }

    public async Task<ResultadoGestion> RestablecerContrasenaAsync(
        int usuarioId,
        string nuevaContrasena,
        CancellationToken cancellationToken = default)
    {
        var usuario = await userManager.FindByIdAsync(usuarioId.ToString());
        if (usuario is null || !usuario.Activo)
        {
            return ResultadoGestion.Fallo("No se encontró un usuario activo.");
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(usuario);
        var resultado = await userManager.ResetPasswordAsync(usuario, token, nuevaContrasena);
        return resultado.Succeeded
            ? ResultadoGestion.Ok()
            : ResultadoGestion.Fallo(TraducirErrores(resultado.Errors));
    }

    private async Task<bool> EsUltimoAdminActivoAsync(Usuario usuario, CancellationToken cancellationToken)
    {
        var adminsActivos = await (from u in db.Usuarios
                                   join ur in db.UserRoles on u.Id equals ur.UserId
                                   join r in db.Roles on ur.RoleId equals r.Id
                                   where u.Activo && r.Name == RolesAcceso.Admin
                                   select u.Id)
            .Distinct()
            .CountAsync(cancellationToken);
        return adminsActivos <= 1 && usuario.Activo;
    }

    private static IReadOnlyList<string> TraducirErrores(IEnumerable<IdentityError> errores) =>
        errores.Select(e => e.Code switch
        {
            "DuplicateUserName" or "DuplicateEmail" => "Ya existe un usuario con ese correo.",
            "InvalidEmail" => "El correo no tiene un formato válido.",
            "PasswordRequiresDigit" => "La contraseña debe incluir al menos un número.",
            "PasswordRequiresLower" => "La contraseña debe incluir al menos una minúscula.",
            "PasswordRequiresUpper" => "La contraseña debe incluir al menos una mayúscula.",
            "PasswordRequiresNonAlphanumeric" => "La contraseña debe incluir al menos un símbolo.",
            "PasswordTooShort" => "La contraseña debe tener al menos 8 caracteres.",
            "PasswordRequiresUniqueChars" => "La contraseña debe tener caracteres distintos.",
            _ => "No se pudo guardar el usuario. Revisa los datos ingresados."
        }).Distinct().ToList();
}
