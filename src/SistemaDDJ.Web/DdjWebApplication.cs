using MudBlazor.Services;
using SistemaDDJ.Web.Components;
using SistemaDDJ.Web.Infrastructure.Persistence;
using SistemaDDJ.Web.Infrastructure.Persistence.Integracion;
using SistemaDDJ.Web.Modules.Acceso;
using SistemaDDJ.Web.Modules.Clientes;
using SistemaDDJ.Web.Modules.Inventario;
using SistemaDDJ.Web.Modules.Notificaciones;
using SistemaDDJ.Web.Modules.Personalizacion;

namespace SistemaDDJ.Web;

// Opciones de hosting para el ejecutable de escritorio. En ejecución normal
// (dotnet run o publish web) se usan los valores por defecto.
public sealed record DdjWebOptions
{
    public string? ConnectionString { get; init; }
    public string? ImageStorageRootPath { get; init; }
    public string? Url { get; init; }
    public string? EnvironmentName { get; init; }
    public string? ContentRootPath { get; init; }
    public bool UseHttpsRedirection { get; init; } = true;
}

public static class DdjWebApplication
{
    public static WebApplication Create(string[] args, DdjWebOptions? options = null)
    {
        options ??= new DdjWebOptions();

        var builderOptions = new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = string.IsNullOrWhiteSpace(options.ContentRootPath) ? null : options.ContentRootPath,
            EnvironmentName = string.IsNullOrWhiteSpace(options.EnvironmentName) ? null : options.EnvironmentName
        };

        var builder = WebApplication.CreateBuilder(builderOptions);

        var overrides = new Dictionary<string, string?>();
        if (!string.IsNullOrWhiteSpace(options.ConnectionString))
            overrides["ConnectionStrings:DefaultConnection"] = options.ConnectionString;
        if (!string.IsNullOrWhiteSpace(options.ImageStorageRootPath))
            overrides["ImageStorage:RootPath"] = options.ImageStorageRootPath;
        if (overrides.Count > 0)
            builder.Configuration.AddInMemoryCollection(overrides);

        if (!string.IsNullOrWhiteSpace(options.Url))
            builder.WebHost.UseUrls(options.Url);

        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();
        builder.Services.AddMudServices();

        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Falta la cadena de conexión 'DefaultConnection'. Configúrala con .NET User Secrets; consulta el README.md.");
        }

        builder.Services
            .AddAccesoModule(connectionString)
            .AddClientesModule(connectionString)
            .AddInventarioModule(connectionString)
            .AddNotificacionesModule(connectionString)
            .AddPersonalizacionModule(connectionString)
            .AddModuleDbContext<IntegracionDbContext>(connectionString, IntegracionDbContext.Schema);

        var app = builder.Build();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error", createScopeForErrors: true);
            app.UseHsts();
        }
        else
        {
            using var scope = app.Services.CreateScope();
            DevelopmentDataSeeder.SeedAsync(scope.ServiceProvider).GetAwaiter().GetResult();
        }

        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        if (options.UseHttpsRedirection)
            app.UseHttpsRedirection();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();

        app.MapStaticAssets();
        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();
        app.MapAccesoEndpoints();
        app.MapInventarioImagenes();

        return app;
    }
}
