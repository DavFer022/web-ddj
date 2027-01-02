using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Acceso.Data;
using SistemaDDJ.Web.Modules.Acceso.Entities;
using SistemaDDJ.Web.Modules.Acceso.Features.GestionarUsuarios;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;

namespace SistemaDDJ.Web.Modules.Acceso.Features.ConfigurarPrimerAdmin;

public sealed record ComandoPrimerAdmin(string Correo, string NombreVisible, string Contrasena);

public sealed class Handler(
    GestionarUsuarios.Handler gestionar,
    AccesoDbContext db,
    UserManager<Usuario> userManager)
{
    public Task<bool> HayUsuariosAsync(CancellationToken cancellationToken = default) =>
        db.Usuarios.AnyAsync(u => u.Activo && u.PasswordHash != null, cancellationToken);

    public async Task<ResultadoGestion> CrearAsync(
        ComandoPrimerAdmin comando,
        CancellationToken cancellationToken = default)
    {
        if (await HayUsuariosAsync(cancellationToken))
        {
            return ResultadoGestion.Fallo("El sistema ya tiene usuarios configurados.");
        }

        var correo = comando.Correo.Trim();
        var existente = await userManager.FindByEmailAsync(correo);
        if (existente is not null)
        {
            // Base migrada: se recupera la cuenta existente conservando su Id y todo su historial.
            existente.UserName = correo;
            existente.NormalizedUserName = correo.ToUpperInvariant();
            existente.NormalizedEmail = correo.ToUpperInvariant();
            existente.NombreVisible = comando.NombreVisible.Trim();
            existente.Activo = true;
            var actualizacion = await userManager.UpdateAsync(existente);
            if (!actualizacion.Succeeded)
            {
                return ResultadoGestion.Fallo("No se pudo actualizar la cuenta existente.");
            }

            if (string.IsNullOrEmpty(existente.PasswordHash))
            {
                var password = await userManager.AddPasswordAsync(existente, comando.Contrasena);
                if (!password.Succeeded) return ResultadoGestion.Fallo("La contraseña no cumple los requisitos.");
            }

            if (!await userManager.IsInRoleAsync(existente, RolesAcceso.Admin))
            {
                var rol = await userManager.AddToRoleAsync(existente, RolesAcceso.Admin);
                if (!rol.Succeeded) return ResultadoGestion.Fallo("No se pudo asignar el rol Admin.");
            }

            return ResultadoGestion.Ok();
        }

        return await gestionar.CrearAsync(
            new ComandoCrearUsuario(correo, comando.NombreVisible, comando.Contrasena, [RolesAcceso.Admin]),
            cancellationToken);
    }
}
