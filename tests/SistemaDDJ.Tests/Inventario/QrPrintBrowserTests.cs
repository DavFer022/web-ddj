using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Net.Sockets;
using System.Text;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Tests.Inventario;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class QrPrintBrowserTests(BaseDatosPruebaInventario bd) : PageTest
{
    private Process? _application;
    private Task<string>? _standardOutput;
    private Task<string>? _standardError;
    private string _baseUrl = string.Empty;

    public override BrowserNewContextOptions ContextOptions() => new()
    {
        ColorScheme = ColorScheme.Dark
    };

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _baseUrl = $"http://127.0.0.1:{ObtenerPuertoLibre()}";
        IniciarAplicacion();
        await EsperarAplicacionAsync();
        await CrearProductoAsync();

        await Page.AddInitScriptAsync("window.__ddjPrintCalls = 0; window.print = () => window.__ddjPrintCalls++;");
        await Page.GotoAsync($"{_baseUrl}/inventario/productos/qr");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Ver etiqueta" }).WaitForAsync();
    }

    public override async Task DisposeAsync()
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
            await base.DisposeAsync();
        }
    }

    [Fact]
    public async Task QrDialogPrintsOnlyTheCodeAndKeepsTheLightPaletteAfterPreview()
    {
        Assert.True(await Page.EvaluateAsync<bool>(
            "() => matchMedia('(prefers-color-scheme: dark)').matches"));
        var appBar = Page.Locator(".mud-appbar");
        var etiquetaButton = Page.GetByRole(AriaRole.Button, new() { Name = "Ver etiqueta" });
        var initialColor = await appBar.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor");
        Assert.Equal("rgb(15, 76, 129)", initialColor);
        var initialButtonColor = await etiquetaButton.EvaluateAsync<string>(
            "element => getComputedStyle(element).borderTopColor");
        Assert.Equal("rgb(15, 76, 129)", initialButtonColor);

        await etiquetaButton.ClickAsync();
        var dialog = Page.Locator(".mud-dialog");
        await dialog.WaitForAsync();

        var qr = dialog.Locator(".qr-print-image");
        await qr.WaitForAsync();
        Assert.True(await qr.IsVisibleAsync());
        var contenidoDialogo = await dialog.InnerTextAsync();
        Assert.DoesNotContain("Bolso de prueba", contenidoDialogo);
        Assert.DoesNotContain("SKU-PLAYWRIGHT-001", contenidoDialogo);
        Assert.Contains("Imprimir", contenidoDialogo, StringComparison.OrdinalIgnoreCase);

        await Page.EvaluateAsync("() => { window.__ddjPrintCalls = 0; window.print = () => window.__ddjPrintCalls++; }");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Imprimir" }).ClickAsync();
        await Page.WaitForFunctionAsync("() => window.__ddjPrintCalls === 1");

        await Page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });
        Assert.True(await qr.IsVisibleAsync());
        Assert.False(await Page.Locator(".qr-print-actions").IsVisibleAsync());
        Assert.False(await Page.Locator(".mud-table-root").IsVisibleAsync());
        var pdf = await Page.PdfAsync(new PagePdfOptions { PrintBackground = true, PreferCSSPageSize = true });
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));

        await Page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Screen });
        var colorAfterPreview = await appBar.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor");
        Assert.Equal(initialColor, colorAfterPreview);
    }

    private async Task CrearProductoAsync()
    {
        await bd.LimpiarAsync();
        await using var db = bd.CrearContexto();
        var categoria = new CategoriaArticulo
        {
            Nombre = "Playwright QR",
            Tipo = ArticuloTipo.PRODUCTO
        };
        db.CategoriasArticulo.Add(categoria);
        await db.SaveChangesAsync();

        var articulo = new Articulo
        {
            Codigo = "PW-QR-001",
            Nombre = "Bolso de prueba",
            Unidad = UnidadMedida.UNIDAD,
            CostoUnitario = 5m,
            CategoriaId = categoria.Id
        };
        db.Articulos.Add(articulo);
        await db.SaveChangesAsync();
        db.Productos.Add(new Producto
        {
            ArticuloId = articulo.Id,
            Sku = "SKU-PLAYWRIGHT-001",
            PrecioVenta = 15.75m
        });
        await db.SaveChangesAsync();
    }

    private void IniciarAplicacion()
    {
        var repositoryRoot = EncontrarRaizDelRepositorio();
        var webProjectDirectory = Path.Combine(repositoryRoot, "src", "SistemaDDJ.Web");
        var testOutput = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        var configuration = testOutput.Parent?.Name;
        if (configuration is not ("Debug" or "Release")) configuration = "Debug";
        var webOutputDirectory = Path.Combine(webProjectDirectory, "bin", configuration, "net10.0");
        var webAssembly = Path.Combine(AppContext.BaseDirectory, "SistemaDDJ.Web.dll");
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
        startInfo.Environment["ASPNETCORE_URLS"] = _baseUrl;
        startInfo.Environment["ConnectionStrings__DefaultConnection"] = bd.CadenaConexion;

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
                await Task.WhenAll(_standardOutput!, _standardError!);
                throw new InvalidOperationException(
                    $"The test web application exited during startup (code {_application.ExitCode}).");
            }

            try
            {
                using var response = await cliente.GetAsync(_baseUrl);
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

    private static int ObtenerPuertoLibre()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string EncontrarRaizDelRepositorio()
    {
        var metadata = typeof(QrPrintBrowserTests).Assembly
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
