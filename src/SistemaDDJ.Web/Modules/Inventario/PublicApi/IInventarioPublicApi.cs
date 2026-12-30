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

public sealed record VentaClienteDto(
    Guid MovimientoId,
    DateTimeOffset OcurridoEn,
    string? Referencia,
    decimal Total);

public sealed record LineaVentaClienteDto(
    string Articulo,
    string Codigo,
    string? Sku,
    decimal Cantidad,
    decimal PrecioUnitario,
    decimal Subtotal);

public interface IInventarioPublicApi
{
    Task<bool> EsInsumoActivoAsync(int articuloId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InsumoResumenDto>> ListarInsumosActivosAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConsumoOrdenDto>> ListarConsumosPorOrdenAsync(
        Guid ordenServicioId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VentaClienteDto>> ListarVentasPorClienteAsync(
        Guid clienteId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LineaVentaClienteDto>> ListarProductosVentaAsync(
        Guid movimientoId,
        CancellationToken cancellationToken = default);
}
