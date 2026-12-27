using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;

namespace SistemaDDJ.Tests.Infrastructure;

// hosts the real web application for Playwright tests against the isolated test database.
public sealed class AppHostBrowser : IAsyncDisposable
{
    private Process? _application;
    private Task<string>? _standardOutput;
    private Task<string>? _standardError;

    public string BaseUrl { get; private set; } = string.Empty;

    public async Task<string> ObtenerSalidaAsync()
    {
        if (_standardOutput is null || _standardError is null) return string.Empty;
        var salida = await Task.WhenAll(_standardOutput, _standardError);
        return string.Join(Environment.NewLine, salida);
    }

    public async Task StartAsync(
        string cadenaConexion,
        IReadOnlyDictionary<string, string>? variables = null)
    {
        BaseUrl = $"http://127.0.0.1:{ObtenerPuertoLibre()}";
        IniciarAplicacion(cadenaConexion, variables);
        await EsperarAplicacionAsync();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_application is { HasExited: false })
            {
                _application.Kill(entireProcessTree: true);
                await _application.WaitForExitAsync();
            }
        }
        finally
        {
            _application?.Dispose();
        }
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
        if (variables is not null)
        {
            foreach (var (clave, valor) in variables) startInfo.Environment[clave] = valor;
        }

        _application = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start the test web application.");
        _standardOutput = _application.StandardOutput.ReadToEndAsync();
        _standardError = _application.StandardError.ReadToEndAsync();
    }

    private async Task EsperarAplicacionAsync()
    {
        using var cliente = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var limite = DateTime.UtcNow.AddSeconds(45);
        while (DateTime.UtcNow < limite)
        {
            if (_application is { HasExited: true })
            {
                var salida = await Task.WhenAll(_standardOutput!, _standardError!);
                throw new InvalidOperationException(
                    $"The test web application exited during startup (code {_application.ExitCode}).\n" +
                    string.Join("\n", salida.Select(s => s.Length > 4000 ? s[^4000..] : s)));
            }

            try
            {
                using var response = await cliente.GetAsync(BaseUrl);
                if (response.IsSuccessStatusCode) return;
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

        throw new TimeoutException("The test web application did not become ready within 45 seconds.");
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
