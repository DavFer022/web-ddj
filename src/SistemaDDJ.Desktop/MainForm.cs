using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SistemaDDJ.Desktop;

public sealed class MainForm : Form
{
    private readonly WebView2 _webView = new();
    private readonly string _url;
    private readonly string _userDataFolder;
    private readonly DesktopLog _log;

    public MainForm(string url, string userDataFolder, DesktopLog log)
    {
        _url = url;
        _userDataFolder = userDataFolder;
        _log = log;

        Text = "Sistema DD&J";
        Width = 1280;
        Height = 800;
        MinimumSize = new Size(1024, 700);
        StartPosition = FormStartPosition.CenterScreen;

        _webView.Dock = DockStyle.Fill;
        Controls.Add(_webView);
        Shown += async (_, _) => await InitializeWebViewAsync();
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(null, _userDataFolder);
            await _webView.EnsureCoreWebView2Async(environment);
            _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            _webView.Source = new Uri(_url);
            _log.Info($"Ventana WebView2 navegando a {_url}.");
        }
        catch (Exception ex)
        {
            _log.Error("No se pudo iniciar WebView2.", ex);
            MessageBox.Show(
                this,
                "No se pudo iniciar la ventana de la aplicación.\n\n" + ex.Message +
                $"\n\nDetalle en: {_log.LogFilePath}",
                "Sistema DD&J",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            Close();
        }
    }
}
