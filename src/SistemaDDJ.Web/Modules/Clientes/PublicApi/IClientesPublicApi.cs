using Microsoft.EntityFrameworkCore.Storage;

namespace SistemaDDJ.Web.Modules.Clientes.PublicApi;

public sealed record ClienteResumenDto(
    Guid Id,
    string Nombre,
    string? Apellido,
    string? Correo,
    string? Telefono,
    bool Activo);

public sealed record ResultadoCuentaDto(IReadOnlyList<string> Errores)
{
    public bool Exitoso => Errores.Count == 0;
}

public sealed record ResultadoRegistroClienteDto(Guid? ClienteId, IReadOnlyList<string> Errores)
{
    public bool Exitoso => Errores.Count == 0;
}

public sealed record EstadoCuentaOrdenDto(
    decimal TotalCargado,
    decimal TotalPagado,
    decimal SaldoPendiente,
    Guid? CargoId);

public interface IClientesPublicApi
{
    Task<ClienteResumenDto?> ObtenerActivoAsync(Guid clienteId, CancellationToken cancellationToken = default);

    Task<ResultadoRegistroClienteDto> RegistrarClienteAsync(
        string nombre,
        string? apellido,
        string? correo,
        string? telefono,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClienteResumenDto>> ListarActivosAsync(CancellationToken cancellationToken = default);

    Task<EstadoCuentaOrdenDto> ObtenerEstadoCuentaOrdenAsync(
        Guid ordenServicioId,
        string? numeroOrden = null,
        CancellationToken cancellationToken = default);

    Task<ResultadoCuentaDto> RegistrarCargoYPagoInicialOrdenAsync(
        Guid clienteId,
        Guid ordenServicioId,
        decimal totalCotizado,
        decimal pagoInicial,
        string metodoPago,
        string? referencia,
        int registradoPorUsuarioId,
        string? numeroOrden = null,
        CancellationToken cancellationToken = default);

    Task<ResultadoCuentaDto> AjustarCargoOrdenAsync(
        Guid ordenServicioId,
        decimal montoRetenido,
        string notas,
        CancellationToken cancellationToken = default);

    // Registra el CARGO de una venta a crédito. Si se recibe la transacción del llamador,
    // comparte su conexión para que venta y cargo se confirmen o reviertan juntos.
    Task<ResultadoCuentaDto> RegistrarCargoVentaCreditoAsync(
        Guid clienteId,
        Guid movimientoInventarioId,
        decimal monto,
        int registradoPorUsuarioId,
        IDbContextTransaction? transaccion = null,
        CancellationToken cancellationToken = default);
}
