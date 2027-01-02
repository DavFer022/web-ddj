using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Components;
using SistemaDDJ.Web.Modules.Acceso;

namespace SistemaDDJ.Tests.Acceso;

[Collection(ColeccionInventario.Nombre)]
public sealed class AccesoHttpTests(BaseDatosPruebaInventario bd)
{
    [Theory]
    [InlineData("/inventario")]
    [InlineData("/clientes")]
    [InlineData("/personalizacion/ordenes")]
    [InlineData("/acceso/usuarios")]
    public async Task RutasProtegidas_SinAutenticar_RedirigenALogin(string ruta)
    {
        await using var factory = CrearFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync(ruta);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/login", response.Headers.Location?.ToString() ?? string.Empty,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_SinUsuariosConContrasena_RedirigeAConfigurarPrimerAdmin()
    {
        await bd.LimpiarAsync();
        await using var factory = CrearFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var login = await client.GetAsync("/login");

        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.EndsWith("/acceso/configurar", login.Headers.Location?.ToString() ?? string.Empty);

        using var configurar = await client.GetAsync("/acceso/configurar");
        Assert.Equal(HttpStatusCode.OK, configurar.StatusCode);
        Assert.Contains("Primer administrador", await configurar.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_EstaDisponibleSinAutenticar()
    {
        await using var factory = CrearFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/login");

        if (!response.IsSuccessStatusCode)
        {
            throw new Xunit.Sdk.XunitException(
                $"HTTP {(int)response.StatusCode}: " + await response.Content.ReadAsStringAsync());
        }

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Acceso al sistema", html);
        Assert.Contains("Iniciar sesión", html);
    }

    [Fact]
    public async Task Login_ConCredencialesValidasDeUsuarioActivo_PermiteIniciarSesion()
    {
        await bd.LimpiarAsync();
        await bd.CrearUsuarioAsync(correo: "valido@pruebas.local");
        await using var factory = CrearFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await IntentarLoginAsync(client, "valido@pruebas.local",
            BaseDatosPruebaInventario.ContrasenaPrueba);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.ToString());
        using var pagina = await client.GetAsync("/inventario");
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
    }

    [Theory]
    [InlineData("valido@pruebas.local", "ContrasenaIncorrecta!")]
    [InlineData("noexiste@pruebas.local", "Prueba123!")]
    [InlineData("inactivo@pruebas.local", "Prueba123!")]
    public async Task Login_RechazaCredencialesInvalidasOInactivoConMensajeGenerico(
        string correo, string contrasena)
    {
        await bd.LimpiarAsync();
        // Siempre existe un usuario activo con contraseña para que /login no redirija a configuración inicial.
        await bd.CrearUsuarioAsync(correo: "valido@pruebas.local");
        if (correo == "inactivo@pruebas.local")
        {
            await bd.CrearUsuarioAsync(activo: false, correo: correo);
        }

        await using var factory = CrearFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await IntentarLoginAsync(client, correo, contrasena);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login?error=1", response.Headers.Location?.ToString());
        using var pagina = await client.GetAsync("/login?error=1");
        var htmlError = await pagina.Content.ReadAsStringAsync();
        Assert.Contains(AccesoEndpoints.ErrorGenerico, WebUtility.HtmlDecode(htmlError));
    }

    [Fact]
    public async Task CerrarSesion_DesdeEndpointHttp_InvalidaCookie()
    {
        await bd.LimpiarAsync();
        var adminId = await bd.CrearUsuarioAsync("Admin");
        await using var factory = CrearFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        (await client.GetAsync($"/__test-signin/{adminId}")).EnsureSuccessStatusCode();
        var html = await (await client.GetAsync("/inventario")).Content.ReadAsStringAsync();
        var token = ExtraerTokenAntiforgery(html);
        using var logout = await client.PostAsync("/acceso/logout",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal("/login", logout.Headers.Location?.ToString());
        using var despues = await client.GetAsync("/inventario");
        Assert.Equal(HttpStatusCode.Redirect, despues.StatusCode);
    }

    [Fact]
    public async Task Login_ConOpcionRecordarme_EnvíaValorOnYPermiteAcceso()
    {
        await bd.LimpiarAsync();
        await bd.CrearUsuarioAsync(correo: "recordarme@pruebas.local");
        await using var factory = CrearFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var html = await (await client.GetAsync("/login")).Content.ReadAsStringAsync();
        using var response = await client.PostAsync("/acceso/login", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["correo"] = "recordarme@pruebas.local",
                ["contrasena"] = BaseDatosPruebaInventario.ContrasenaPrueba,
                ["recordarme"] = "on",
                ["__RequestVerificationToken"] = ExtraerTokenAntiforgery(html)
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.ToString());
        Assert.Contains("expires=", string.Join(";", response.Headers.GetValues("Set-Cookie")),
            StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<HttpResponseMessage> IntentarLoginAsync(
        HttpClient client, string correo, string contrasena)
    {
        var html = await (await client.GetAsync("/login")).Content.ReadAsStringAsync();
        return await client.PostAsync("/acceso/login", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["correo"] = correo,
                ["contrasena"] = contrasena,
                ["__RequestVerificationToken"] = ExtraerTokenAntiforgery(html)
            }));
    }

    private static string ExtraerTokenAntiforgery(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        if (!match.Success)
        {
            match = Regex.Match(html, "value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
        }

        Assert.True(match.Success,
            "No se encontró el token antiforgery en /login: " +
            html[..Math.Min(html.Length, 1500)]);
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    [Fact]
    public async Task RutasProtegidas_TrabajadorPuedeOperarPeroNoGestionarUsuarios()
    {
        await bd.LimpiarAsync();
        var trabajadorId = await bd.CrearUsuarioAsync("Trabajador");
        await using var factory = CrearFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        (await client.GetAsync($"/__test-signin/{trabajadorId}")).EnsureSuccessStatusCode();
        using var inventario = await client.GetAsync("/inventario");
        Assert.Equal(HttpStatusCode.OK, inventario.StatusCode);
        Assert.Contains("Resumen de existencias y catálogo", await inventario.Content.ReadAsStringAsync());

        using var usuarios = await client.GetAsync("/acceso/usuarios");
        Assert.Equal(HttpStatusCode.Redirect, usuarios.StatusCode);
        Assert.Contains("/login", usuarios.Headers.Location?.ToString() ?? string.Empty);
    }

    [Fact]
    public async Task RutasProtegidas_AdminPuedeGestionarUsuarios()
    {
        await bd.LimpiarAsync();
        var adminId = await bd.CrearUsuarioAsync("Admin");
        await using var factory = CrearFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        (await client.GetAsync($"/__test-signin/{adminId}")).EnsureSuccessStatusCode();
        using var usuarios = await client.GetAsync("/acceso/usuarios");

        Assert.Equal(HttpStatusCode.OK, usuarios.StatusCode);
        Assert.Contains("Usuarios y roles", await usuarios.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CerrarSesion_InvalidaCookieYRedirigeAlLogin()
    {
        await bd.LimpiarAsync();
        var adminId = await bd.CrearUsuarioAsync("Admin");
        await using var factory = CrearFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        (await client.GetAsync($"/__test-signin/{adminId}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/inventario")).StatusCode);

        (await client.GetAsync("/__test-signout")).EnsureSuccessStatusCode();

        using var despues = await client.GetAsync("/inventario");
        Assert.Equal(HttpStatusCode.Redirect, despues.StatusCode);
        Assert.Contains("/login", despues.Headers.Location?.ToString() ?? string.Empty);
    }

    [Fact]
    public async Task UsuarioDesactivado_ConCookieVigente_PierdeAccesoInmediatamente()
    {
        await bd.LimpiarAsync();
        var trabajadorId = await bd.CrearUsuarioAsync("Trabajador");
        await using var factory = CrearFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        (await client.GetAsync($"/__test-signin/{trabajadorId}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/inventario")).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var gestionar = scope.ServiceProvider
                .GetRequiredService<SistemaDDJ.Web.Modules.Acceso.Features.GestionarUsuarios.Handler>();
            var resultado = await gestionar.CambiarEstadoAsync(trabajadorId, false);
            Assert.True(resultado.Exito);
        }

        using var despues = await client.GetAsync("/inventario");
        Assert.Equal(HttpStatusCode.Redirect, despues.StatusCode);
        Assert.Contains("/login", despues.Headers.Location?.ToString() ?? string.Empty);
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

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureTestServices(servicios =>
                servicios.AddSingleton<IStartupFilter, PruebasSignInStartupFilter>());
        }
    }
}
