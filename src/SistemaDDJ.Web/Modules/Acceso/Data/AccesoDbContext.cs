using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Infrastructure.Persistence;
using SistemaDDJ.Web.Modules.Acceso.Data.Configurations;
using SistemaDDJ.Web.Modules.Acceso.Entities;

namespace SistemaDDJ.Web.Modules.Acceso.Data;

public sealed class AccesoDbContext(DbContextOptions<AccesoDbContext> options)
    : IdentityDbContext<Usuario, Rol, int>(options)
{
    public const string Schema = "acceso";

    // Aliases para conservar los nombres usados por el resto del módulo y las pruebas.
    public DbSet<Usuario> Usuarios => Users;
    public DbSet<IdentityUserRole<int>> UsuarioRoles => UserRoles;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyModuleConventions(Schema);
        modelBuilder.ApplyConfiguration(new UsuarioConfiguration());
        modelBuilder.ApplyConfiguration(new RolConfiguration());
        modelBuilder.ApplyConfiguration(new UsuarioRolConfiguration());
        modelBuilder.Entity<IdentityUserClaim<int>>().ToTable("usuario_claim", Schema);
        modelBuilder.Entity<IdentityUserLogin<int>>().ToTable("usuario_login", Schema);
        modelBuilder.Entity<IdentityUserToken<int>>().ToTable("usuario_token", Schema);
        modelBuilder.Entity<IdentityRoleClaim<int>>().ToTable("rol_claim", Schema);
    }
}
