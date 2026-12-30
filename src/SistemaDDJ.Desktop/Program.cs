namespace SistemaDDJ.Desktop;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--smoke-test", StringComparer.OrdinalIgnoreCase))
            return RunSmokeTestAsync(args).GetAwaiter().GetResult();

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using var mutex = new Mutex(true, @"Local\SistemaDDJ.Desktop", out var isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show(
                "Sistema DD&J ya está abierto.",
                "Sistema DD&J",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return 0;
        }

        DesktopRuntime? runtime = null;
        DesktopLog? log = null;
        try
        {
            var paths = DesktopPaths.Resolve(args);
            paths.EnsureCreated();
            log = new DesktopLog(paths.Logs);
            log.Info($"Iniciando Sistema DD&J. Datos: {paths.DataRoot}");

            runtime = DesktopRuntime.StartAsync(paths, log).GetAwaiter().GetResult();
            Application.Run(new MainForm(runtime.Url, paths.WebView2, log));
            return 0;
        }
        catch (Exception ex)
        {
            log?.Error("Error fatal al iniciar la aplicación.", ex);
            MessageBox.Show(
                "No se pudo iniciar Sistema DD&J.\n\n" + ex.Message +
                (log is not null ? $"\n\nDetalle en: {log.LogFilePath}" : string.Empty),
                "Sistema DD&J",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
        finally
        {
            try { runtime?.StopAsync().GetAwaiter().GetResult(); } catch { /* cierre best effort */ }
            log?.Info("Aplicación cerrada.");
        }
    }

    private static async Task<int> RunSmokeTestAsync(string[] args)
    {
        DesktopLog? log = null;
        DesktopRuntime? runtime = null;
        try
        {
            var paths = DesktopPaths.Resolve(args);
            paths.EnsureCreated();
            log = new DesktopLog(paths.Logs);
            runtime = await DesktopRuntime.StartAsync(paths, log);

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            using var response = await http.GetAsync(runtime.Url + "/");
            response.EnsureSuccessStatusCode();
            var html = await response.Content.ReadAsStringAsync();
            if (!html.Contains("Sistema DD", StringComparison.Ordinal))
                throw new InvalidOperationException("La página principal no contiene 'Sistema DD'.");

            var baseUri = new Uri(runtime.Url + "/");
            var assets = System.Text.RegularExpressions.Regex
                .Matches(html, "(?:src|href)=\"([^\"]+\\.(?:js|css)[^\"]*)\"")
                .Select(match => match.Groups[1].Value)
                .Where(path => !path.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (assets.Count == 0)
                throw new InvalidOperationException("La página principal no referencia recursos estáticos.");
            foreach (var asset in assets)
            {
                using var assetResponse = await http.GetAsync(new Uri(baseUri, asset));
                if (!assetResponse.IsSuccessStatusCode)
                    throw new InvalidOperationException($"El recurso estático {asset} respondió {(int)assetResponse.StatusCode}.");
            }

            log.Info($"SMOKE OK: página principal y {assets.Count} recursos estáticos servidos correctamente.");
            return 0;
        }
        catch (Exception ex)
        {
            log?.Error("Smoke test falló.", ex);
            return 1;
        }
        finally
        {
            if (runtime is not null) await runtime.StopAsync();
        }
    }
}
