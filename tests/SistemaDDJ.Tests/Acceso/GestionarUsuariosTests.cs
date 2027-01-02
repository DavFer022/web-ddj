using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Components;
using SistemaDDJ.Web.Modules.Acceso.Data;
using SistemaDDJ.Web.Modules.Acceso.Entities;
using SistemaDDJ.Web.Modules.Acceso.Features.ConfigurarPrimerAdmin;
using SistemaDDJ.Web.Modules.Acceso.Features.GestionarUsuarios;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using GestionarUsuariosHandler = SistemaDDJ.Web.Modules.Acceso.Features.GestionarUsuarios.Handler;
using ConfigurarPrimerAdminHandler = SistemaDDJ.Web.Modules.Acceso.Features.ConfigurarPrimerAdmin.Handler;

namespace SistemaDDJ.Tests.Acceso;

[Collection(ColeccionInventario.Nombre)]
public sealed class GestionarUsuariosTests(BaseDatosPruebaInventario bd)
{
    [Fact]
    public async Task CrearUsuario_CorreoDuplicadoSinDistinguirMayusculas_Rechaza()
    {
        await bd.LimpiarAsync();
        await using var factory = CrearFactory();
        using var scope = factory.Services.CreateScope();
        var gestionar = scope.ServiceProvider.GetRequiredService<GestionarUsuariosHandler>();

        var primero = await gestionar.CrearAsync(
            new ComandoCrearUsuario("ana@ddj.local", "Ana", "Clave123!", [RolesAcceso.Trabajador]));
        Assert.True(primero.Exito);

        var duplicado = await gestionar.CrearAsync(
            new ComandoCrearUsuario("ANA@ddj.local", "Otra Ana", "Clave123!", [RolesAcceso.Trabajador]));

        Assert.False(duplicado.Exito);
        Assert.Contains("Ya existe un usuario con ese correo.", duplicado.Errores);
    }

    [Fact]
    public async Task CrearUsuario_ConVariosRoles_GuardaContrasenaYRoles()
    {
        await bd.LimpiarAsync();
        await using var factory = CrearFactory();
        using var scope = factory.Services.CreateScope();
        var gestionar = scope.ServiceProvider.GetRequiredService<GestionarUsuariosHandler>();

        var creacion = await gestionar.CrearAsync(new ComandoCrearUsuario(
            "multirole@ddj.local", "Multi Rol", "Clave123!",
            [RolesAcceso.Admin, RolesAcceso.Trabajador]));
        Assert.True(creacion.Exito);

        var usuarios = await gestionar.ListarAsync();
        var usuario = Assert.Single(usuarios, u => u.Correo == "multirole@ddj.local");
        Assert.Equal(2, usuario.Roles.Count);
        Assert.Contains(RolesAcceso.Admin, usuario.Roles);
        Assert.Contains(RolesAcceso.Trabajador, usuario.Roles);

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var entidad = await userManager.FindByEmailAsync("multirole@ddj.local");
        Assert.NotNull(entidad);
        Assert.True(await userManager.CheckPasswordAsync(entidad, "Clave123!"));
    }

    [Fact]
    public async Task DesactivarUsuario_ConservaHistorialYRevocaElAcceso()
    {
        await bd.LimpiarAsync();
        await using var factory = CrearFactory();
        using var scope = factory.Services.CreateScope();
        var gestionar = scope.ServiceProvider.GetRequiredService<GestionarUsuariosHandler>();

        var creacion = await gestionar.CrearAsync(new ComandoCrearUsuario(
            "historial@ddj.local", "Con historial", "Clave123!", [RolesAcceso.Trabajador]));
        Assert.True(creacion.Exito);
        var usuario = Assert.Single(await gestionar.ListarAsync(), u => u.Correo == "historial@ddj.local");
        var clienteId = await bd.CrearClienteAsync();
        var ordenId = await bd.CrearOrdenServicioAsync(clienteId, usuario.Id);

        var baja = await gestionar.CambiarEstadoAsync(usuario.Id, false);
        Assert.True(baja.Exito);

        var inactivo = Assert.Single(await gestionar.ListarAsync(), u => u.Id == usuario.Id);
        Assert.False(inactivo.Activo);
        await using var personalizacion = bd.CrearContextoPersonalizacion();
        Assert.True(await personalizacion.OrdenesServicio.AnyAsync(o => o.Id == ordenId && o.CreadoPorUsuarioId == usuario.Id));
    }

    [Fact]
    public async Task UltimoAdminActivo_NoPuedeDesactivarseNiQuitarseElRol()
    {
        await bd.LimpiarAsync();
        await using var factory = CrearFactory();
        using var scope = factory.Services.CreateScope();
        var gestionar = scope.ServiceProvider.GetRequiredService<GestionarUsuariosHandler>();

        var creacion = await gestionar.CrearAsync(new ComandoCrearUsuario(
            "admin1@ddj.local", "Admin Uno", "Clave123!", [RolesAcceso.Admin]));
        Assert.True(creacion.Exito);
        var admin = Assert.Single(await gestionar.ListarAsync(), u => u.Correo == "admin1@ddj.local");

        var baja = await gestionar.CambiarEstadoAsync(admin.Id, false);
        Assert.False(baja.Exito);
        Assert.Contains("último administrador activo", baja.Errores.Single());

        var quitarRol = await gestionar.ActualizarAsync(
            admin.Id, admin.NombreVisible, [RolesAcceso.Trabajador]);
        Assert.False(quitarRol.Exito);
        Assert.Contains("último administrador activo", quitarRol.Errores.Single());
    }

    [Fact]
    public async Task ConDosAdmins_PuedeDesactivarUnoYQuitarleElRol()
    {
        await bd.LimpiarAsync();
        await using var factory = CrearFactory();
        using var scope = factory.Services.CreateScope();
        var gestionar = scope.ServiceProvider.GetRequiredService<GestionarUsuariosHandler>();

        Assert.True((await gestionar.CrearAsync(new ComandoCrearUsuario(
            "admin1@ddj.local", "Admin Uno", "Clave123!", [RolesAcceso.Admin]))).Exito);
        Assert.True((await gestionar.CrearAsync(new ComandoCrearUsuario(
            "admin2@ddj.local", "Admin Dos", "Clave123!", [RolesAcceso.Admin]))).Exito);

        var primero = Assert.Single(await gestionar.ListarAsync(), u => u.Correo == "admin1@ddj.local");
        var baja = await gestionar.CambiarEstadoAsync(primero.Id, false);
        Assert.True(baja.Exito);

        var reactivacion = await gestionar.CambiarEstadoAsync(primero.Id, true);
        Assert.True(reactivacion.Exito);
        var quitarRol = await gestionar.ActualizarAsync(
            primero.Id, primero.NombreVisible, [RolesAcceso.Trabajador]);
        Assert.True(quitarRol.Exito);
    }

    [Fact]
    public async Task RestablecerContrasena_CambiaCredencialesValidas()
    {
        await bd.LimpiarAsync();
        await using var factory = CrearFactory();
        using var scope = factory.Services.CreateScope();
        var gestionar = scope.ServiceProvider.GetRequiredService<GestionarUsuariosHandler>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();

        Assert.True((await gestionar.CrearAsync(new ComandoCrearUsuario(
            "reset@ddj.local", "Reset", "Clave123!", [RolesAcceso.Trabajador]))).Exito);
        var usuario = Assert.Single(await gestionar.ListarAsync(), u => u.Correo == "reset@ddj.local");

        var reseteo = await gestionar.RestablecerContrasenaAsync(usuario.Id, "NuevaClave456!");
        Assert.True(reseteo.Exito);

        var entidad = await userManager.FindByEmailAsync("reset@ddj.local");
        Assert.NotNull(entidad);
        Assert.False(await userManager.CheckPasswordAsync(entidad, "Clave123!"));
        Assert.True(await userManager.CheckPasswordAsync(entidad, "NuevaClave456!"));
    }

    [Fact]
    public async Task ConfigurarPrimerAdmin_BaseMigradaSinContrasena_RecuperaCuentaConservandoId()
    {
        await bd.LimpiarAsync();
        await using var factory = CrearFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccesoDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var gestionar = scope.ServiceProvider.GetRequiredService<ConfigurarPrimerAdminHandler>();

        // Usuario previo a Identity: existe con Id e historial, pero sin password_hash.
        var preexistente = new Usuario
        {
            UserName = "admin@ddj.local",
            Email = "admin@ddj.local",
            NormalizedUserName = "ADMIN@DDJ.LOCAL",
            NormalizedEmail = "ADMIN@DDJ.LOCAL",
            SecurityStamp = Guid.NewGuid().ToString(),
            NombreVisible = "Administrador histórico",
            Activo = true,
            CreadoEn = DateTimeOffset.UtcNow
        };
        db.Usuarios.Add(preexistente);
        await db.SaveChangesAsync();
        var idOriginal = preexistente.Id;
        var rolAdmin = await db.Roles.Where(r => r.Name == RolesAcceso.Admin)
            .Select(r => r.Id).SingleAsync();
        db.UsuarioRoles.Add(new IdentityUserRole<int> { UserId = idOriginal, RoleId = rolAdmin });
        await db.SaveChangesAsync();

        Assert.False(await gestionar.HayUsuariosAsync());
        var resultado = await gestionar.CrearAsync(
            new ComandoPrimerAdmin("admin@ddj.local", "Administrador recuperado", "ClaveNueva123!"));
        Assert.True(resultado.Exito);

        var recuperado = await userManager.FindByEmailAsync("admin@ddj.local");
        Assert.NotNull(recuperado);
        Assert.Equal(idOriginal, recuperado.Id);
        Assert.True(await userManager.CheckPasswordAsync(recuperado, "ClaveNueva123!"));
        Assert.True(await gestionar.HayUsuariosAsync());
    }

    private WebApplicationFactory<App> CrearFactory() => new TestApplicationFactory(bd.CadenaConexion);

    private sealed class TestApplicationFactory(string connectionString) : WebApplicationFactory<App>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.ConfigureHostConfiguration(configuration =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = connectionString
                }));

            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseSetting(Microsoft.AspNetCore.Hosting.WebHostDefaults.ApplicationKey, "SistemaDDJ.Web");
    }
}
