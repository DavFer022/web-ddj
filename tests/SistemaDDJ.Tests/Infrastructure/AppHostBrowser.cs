using System.Diagnostics;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using SistemaDDJ.Web.Modules.Acceso.Data;
using SistemaDDJ.Web.Modules.Acceso.Entities;
using SistemaDDJ.Web.Modules.Acceso.PublicApi;

namespace SistemaDDJ.Tests.Infrastructure;

// hosts the real web application for Playwright tests against the isolated test database.
public sealed class AppHostBrowser : IAsyncDisposable
{
    private const int MaxCaracteresSalida = 16000;
    private readonly StringBuilder _salida = new();
    private readonly object _salidaLock = new();
    private Process? _application;

    public const string CorreoNavegador = "navegador@pruebas.local";

    public string BaseUrl { get; private set; } = string.Empty;

    // Captura acotada y no bloqueante: no espera a que el proceso hijo termine.
    public Task<string> ObtenerSalidaAsync()
    {
        lock (_salidaLock)
        {
            return Task.FromResult(_salida.ToString());
        }
    }

    public async Task StartAsync(
        string cadenaConexion,
        IReadOnlyDictionary<string, string>? variables = null)
    {
        BaseUrl = $"http://127.0.0.1:{ObtenerPuertoLibre()}";
        // Se crea antes de arrancar el host para que DevelopmentDataSeeder no siembre datos extra.
        await AsegurarUsuarioNavegadorAsync(cadenaConexion);
        IniciarAplicacion(cadenaConexion, variables);
        await EsperarAplicacionAsync();
    }

    public async Task IniciarSesionAsync(IPage page)
    {
        await IrAAsync(page, $"{BaseUrl}/login");
        await page.Locator("input[name='correo']").FillAsync(CorreoNavegador);
        await page.Locator("input[name='contrasena']").FillAsync(BaseDatosPruebaInventario.ContrasenaPrueba);
        var circuito = EscucharCircuitoAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Iniciar sesión" }).ClickAsync();
        try
        {
            await page.WaitForURLAsync(url => !url.Contains("/login"));
        }
        catch (TimeoutException)
        {
            var contenido = await page.ContentAsync();
            throw new TimeoutException(
                $"Login no navegó; URL={page.Url}; contenido={contenido[..Math.Min(contenido.Length, 500)]}");
        }

        await circuito;
    }

    // Navega y espera a que el circuito Interactive Server esté conectado antes de interactuar.
    public static async Task IrAAsync(IPage page, string url)
    {
        var circuito = EscucharCircuitoAsync(page);
        await page.GotoAsync(url);
        await circuito;
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    private static async Task EscucharCircuitoAsync(IPage page)
    {
        var conectado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnWebSocket(object? sender, IWebSocket ws)
        {
            if (ws.Url.Contains("/_blazor?id=")) conectado.TrySetResult();
        }

        page.WebSocket += OnWebSocket;
        try
        {
            await Task.WhenAny(conectado.Task, Task.Delay(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            page.WebSocket -= OnWebSocket;
        }

        // El WebSocket se abre antes de que Blazor enlace los handlers interactivos (_bl_...).
        await page.WaitForFunctionAsync(
            "() => [...document.querySelectorAll('button, input, a')]" +
            ".some(e => [...e.attributes].some(a => a.name.startsWith('_bl_')))",
            options: new() { Timeout = 8000 });
    }

    private static async Task AsegurarUsuarioNavegadorAsync(string cadenaConexion)
    {
        var opciones = new DbContextOptionsBuilder<AccesoDbContext>()
            .UseNpgsql(cadenaConexion)
            .Options;
        await using var db = new AccesoDbContext(opciones);
        if (await db.Usuarios.AnyAsync(u => u.Email == CorreoNavegador)) return;

        var usuario = new Usuario
        {
            UserName = CorreoNavegador,
            Email = CorreoNavegador,
            NormalizedUserName = CorreoNavegador.ToUpperInvariant(),
            NormalizedEmail = CorreoNavegador.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(),
            NombreVisible = "Navegador de pruebas",
            Activo = true,
            CreadoEn = DateTimeOffset.UtcNow
        };
        usuario.PasswordHash = new PasswordHasher<Usuario>().HashPassword(
            usuario, BaseDatosPruebaInventario.ContrasenaPrueba);
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();

        var rolAdmin = await db.Roles.Where(r => r.Name == RolesAcceso.Admin)
            .Select(r => r.Id).SingleAsync();
        db.UsuarioRoles.Add(new IdentityUserRole<int> { UserId = usuario.Id, RoleId = rolAdmin });
        await db.SaveChangesAsync();
    }

    public ValueTask DisposeAsync()
    {
        try
        {
            MatarAplicacion();
        }
        finally
        {
            _application?.Dispose();
        }

        return ValueTask.CompletedTask;
    }

    private void IniciarAplicacion(string cadenaConexion, IReadOnlyDictionary<string, string>? variables)
    {
        var repositoryRoot = EncontrarRaizDelRepositorio();
        var webProjectDirectory = Path.Combine(repositoryRoot, "src", "SistemaDDJ.Web");
        var testOutput = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        var configuration = testOutput.Parent?.Name;
        if (configuration is not ("Debug" or "Release")) configuration = "Debug";
        var webOutputDirectory = ObtenerDirectorioSalidaWeb(testOutput, webProjectDirectory, configuration);
        var webAssembly = Path.Combine(webOutputDirectory, "SistemaDDJ.Web.dll");
        if (!File.Exists(webAssembly))
            webAssembly = Path.Combine(AppContext.BaseDirectory, "SistemaDDJ.Web.dll");
        var webRuntimeConfig = Path.Combine(webOutputDirectory, "SistemaDDJ.Web.runtimeconfig.json");
        var webDependencies = Path.Combine(webOutputDirectory, "SistemaDDJ.Web.deps.json");
        if (!File.Exists(webAssembly))
            throw new FileNotFoundException("Build SistemaDDJ.Web before running the browser tests.", webAssembly);

        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = webProjectDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("exec");
        startInfo.ArgumentList.Add("--runtimeconfig");
        startInfo.ArgumentList.Add(webRuntimeConfig);
        startInfo.ArgumentList.Add("--depsfile");
        startInfo.ArgumentList.Add(webDependencies);
        startInfo.ArgumentList.Add(webAssembly);
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        startInfo.Environment["DOTNET_ENVIRONMENT"] = "Development";
        startInfo.Environment["ASPNETCORE_URLS"] = BaseUrl;
        startInfo.Environment["ConnectionStrings__DefaultConnection"] = cadenaConexion;
        startInfo.Environment["Logging__LogLevel__Default"] = "Warning";
        startInfo.Environment["Logging__LogLevel__Microsoft.EntityFrameworkCore"] = "Warning";
        if (variables is not null)
        {
            foreach (var (clave, valor) in variables) startInfo.Environment[clave] = valor;
        }

        _application = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start the test web application.");
        _ = CapturarSalidaAsync(_application.StandardOutput);
        _ = CapturarSalidaAsync(_application.StandardError);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => MatarAplicacion();
    }

    private async Task EsperarAplicacionAsync()
    {
        using var cliente = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        const int timeoutSegundos = 25;
        var limite = DateTime.UtcNow.AddSeconds(timeoutSegundos);
        while (DateTime.UtcNow < limite)
        {
            if (_application is { HasExited: true })
            {
                throw new InvalidOperationException(
                    $"The test web application exited during startup (code {_application.ExitCode}).\n" +
                    await ObtenerSalidaAsync());
            }

            try
            {
                using var response = await cliente.GetAsync(BaseUrl);
                if (response.IsSuccessStatusCode) return;

                var cuerpo = await response.Content.ReadAsStringAsync();
                throw new InvalidOperationException(
                    $"The test web application returned HTTP {(int)response.StatusCode} at '{BaseUrl}'.\n" +
                    $"Body: {cuerpo[..Math.Min(cuerpo.Length, 1500)]}\n" +
                    await ObtenerSalidaAsync());
            }
            catch (HttpRequestException)
            {
                // The local Kestrel process is not listening yet.
            }
            catch (TaskCanceledException)
            {
                // Retry a slow startup until the bounded readiness timeout expires.
            }

            await Task.Delay(250);
        }

        throw new TimeoutException(
            $"The test web application did not become ready within {timeoutSegundos} seconds.\n" +
            await ObtenerSalidaAsync());
    }

    private async Task CapturarSalidaAsync(StreamReader lector)
    {
        var buffer = new char[1024];
        try
        {
            while (true)
            {
                var leidos = await lector.ReadAsync(buffer, 0, buffer.Length);
                if (leidos == 0) return;
                lock (_salidaLock)
                {
                    _salida.Append(buffer, 0, leidos);
                    if (_salida.Length > MaxCaracteresSalida)
                    {
                        _salida.Remove(0, _salida.Length - MaxCaracteresSalida);
                    }
                }
            }
        }
        catch (IOException)
        {
            // El proceso hijo cerró el stream al terminar.
        }
    }

    private void MatarAplicacion()
    {
        try
        {
            if (_application is { HasExited: false })
            {
                _application.Kill(entireProcessTree: true);
                _application.WaitForExit(5000);
            }
        }
        catch (InvalidOperationException)
        {
            // El proceso ya terminó.
        }
    }

    private static string ObtenerDirectorioSalidaWeb(DirectoryInfo testOutput, string webProjectDirectory, string configuration)
    {
        // With --artifacts-path the sibling project output holds the web deps file; the copy in the
        // test output describes the test project's dependency graph and cannot host the app.
        var directorioArtefactos = Path.Combine(testOutput.Parent?.Parent?.FullName ?? string.Empty,
            "SistemaDDJ.Web", testOutput.Name);
        if (File.Exists(Path.Combine(directorioArtefactos, "SistemaDDJ.Web.deps.json")))
            return directorioArtefactos;
        return Path.Combine(webProjectDirectory, "bin", configuration, "net10.0");
    }

    private static int ObtenerPuertoLibre()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string EncontrarRaizDelRepositorio()
    {
        var metadata = typeof(AppHostBrowser).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "RepositoryRoot")?.Value;
        if (!string.IsNullOrWhiteSpace(metadata))
        {
            var root = Path.GetFullPath(metadata);
            if (File.Exists(Path.Combine(root, "SistemaDDJ.sln"))) return root;
        }

        foreach (var inicio in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            var directorio = new DirectoryInfo(inicio);
            while (directorio is not null)
            {
                if (File.Exists(Path.Combine(directorio.FullName, "SistemaDDJ.sln")))
                    return directorio.FullName;
                directorio = directorio.Parent;
            }
        }

        throw new DirectoryNotFoundException("Could not locate SistemaDDJ.sln for the browser test host.");
    }
}
