using SistemaDDJ.Web.Modules.Acceso.PublicApi;
using SistemaDDJ.Web.Modules.Inventario.Features.ImagenesProducto;

namespace SistemaDDJ.Web.Modules.Inventario;

public static class InventarioEndpoints
{
    public static IEndpointRouteBuilder MapInventarioImagenes(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/inventario/imagenes/{articuloId:int}", async (
            int articuloId,
            ConsultarImagenProducto.Handler handler,
            CancellationToken cancellationToken) =>
        {
            var archivo = await handler.ObtenerArchivoAsync(articuloId, cancellationToken);
            return archivo is null
                ? Results.NotFound()
                : Results.File(archivo.Contenido, archivo.ContentType, fileDownloadName: null,
                    enableRangeProcessing: true);
        }).RequireAuthorization(PoliticasAcceso.Operador);

        return endpoints;
    }
}
