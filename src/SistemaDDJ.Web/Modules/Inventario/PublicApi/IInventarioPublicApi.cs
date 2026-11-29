namespace SistemaDDJ.Web.Modules.Inventario.PublicApi;

public sealed record InsumoResumenDto(
    int ArticuloId,
    string Codigo,
    string Nombre,
    string Unidad,
    decimal CostoUnitario);

public sealed record ConsumoOrdenDto(
    Guid MovimientoId,
    DateTimeOffset OcurridoEn,
    int ArticuloId,
    string Codigo,
    string Nombre,
    decimal Cantidad,
    bool EsMerma);

public interface IInventarioPublicApi
{
    Task<bool> EsInsumoActivoAsync(int articuloId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InsumoResumenDto>> ListarInsumosActivosAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConsumoOrdenDto>> ListarConsumosPorOrdenAsync(
        Guid ordenServicioId,
        CancellationToken cancellationToken = default);
}
