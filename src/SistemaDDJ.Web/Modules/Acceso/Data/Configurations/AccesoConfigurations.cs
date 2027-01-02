using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaDDJ.Web.Modules.Acceso.Entities;

namespace SistemaDDJ.Web.Modules.Acceso.Data.Configurations;

public static class RolIds
{
    public const int Admin = 1;
    public const int Trabajador = 2;
}

public sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuario", AccesoDbContext.Schema);
        builder.Property(x => x.Email).HasColumnName("correo").HasMaxLength(255).IsRequired();
        builder.Property(x => x.NormalizedEmail).HasColumnName("correo_normalizado").HasMaxLength(255);
        builder.HasIndex(x => x.NormalizedEmail)
            .HasDatabaseName("usuario_correo_normalizado_idx")
            .IsUnique();
        builder.Property(x => x.NombreVisible).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Activo).HasDefaultValue(true);
        builder.Property(x => x.CreadoEn).HasDefaultValueSql("now()");
    }
}

public sealed class RolConfiguration : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> builder)
    {
        builder.ToTable("rol", AccesoDbContext.Schema);
        builder.Property(x => x.Name).HasColumnName("nombre").HasMaxLength(50).IsRequired();
        builder.HasIndex(x => x.NormalizedName)
            .HasDatabaseName("rol_normalized_name_idx")
            .IsUnique();

        builder.HasData(
            new Rol
            {
                Id = RolIds.Admin,
                Name = "Admin",
                NormalizedName = "ADMIN",
                ConcurrencyStamp = "ddj-rol-admin"
            },
            new Rol
            {
                Id = RolIds.Trabajador,
                Name = "Trabajador",
                NormalizedName = "TRABAJADOR",
                ConcurrencyStamp = "ddj-rol-trabajador"
            });
    }
}

public sealed class UsuarioRolConfiguration : IEntityTypeConfiguration<IdentityUserRole<int>>
{
    public void Configure(EntityTypeBuilder<IdentityUserRole<int>> builder)
    {
        builder.ToTable("usuario_rol", AccesoDbContext.Schema);
        builder.Property(x => x.UserId).HasColumnName("usuario_id");
        builder.Property(x => x.RoleId).HasColumnName("rol_id");
    }
}
