using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;
using SistemaDDJ.Web.Modules.Clientes.Features.RegistrarCliente;
using SistemaDDJ.Web.Modules.Clientes.PublicApi;

namespace SistemaDDJ.Web.Modules.Clientes.Features;

public sealed class ClientesPublicApi(ClientesDbContext db) : IClientesPublicApi
{
    public async Task<ClienteResumenDto?> ObtenerActivoAsync(
        Guid clienteId,
        CancellationToken cancellationToken = default)
    {
        var cliente = await db.Clientes.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == clienteId && c.Activo, cancellationToken);
        return cliente is null ? null : Mapear(cliente);
    }

    public async Task<ResultadoRegistroClienteDto> RegistrarClienteAsync(
        string nombre,
        string? apellido,
        string? correo,
        string? telefono,
        CancellationToken cancellationToken = default)
    {
        var resultado = await new RegistrarCliente.RegistrarCliente.Handler(db).HandleAsync(
            new RegistrarCliente.RegistrarCliente.Command(nombre, apellido, correo, telefono), cancellationToken);
        return new ResultadoRegistroClienteDto(resultado.ClienteId, resultado.Errores);
    }

    public async Task<IReadOnlyList<ClienteResumenDto>> ListarActivosAsync(
        CancellationToken cancellationToken = default)
    {
        var clientes = await db.Clientes.AsNoTracking()
            .Where(c => c.Activo)
            .OrderBy(c => c.Nombre)
            .ThenBy(c => c.Apellido)
            .ToListAsync(cancellationToken);
        return clientes.Select(Mapear).ToList();
    }

    public async Task<EstadoCuentaOrdenDto> ObtenerEstadoCuentaOrdenAsync(
        Guid ordenServicioId,
        string? numeroOrden = null,
        CancellationToken cancellationToken = default)
    {
        var movimientos = await db.MovimientosCuentaCliente.AsNoTracking()
            .Where(m => m.OrdenServicioId == ordenServicioId
                        || (m.TipoMovimiento == TipoMovimientoCuenta.PAGO && m.Notas != null
                            && (m.Notas.Contains(ordenServicioId.ToString())
                                || (numeroOrden != null && m.Notas.Contains(numeroOrden)))))
            .ToListAsync(cancellationToken);

        var cargo = movimientos.FirstOrDefault(m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO);
        var totalCargado = movimientos.Where(m => m.TipoMovimiento == TipoMovimientoCuenta.CARGO).Sum(m => m.Monto);
        var totalPagado = movimientos.Where(m => m.TipoMovimiento == TipoMovimientoCuenta.PAGO).Sum(m => m.Monto);
        return new EstadoCuentaOrdenDto(totalCargado, totalPagado, totalCargado - totalPagado, cargo?.Id);
    }

    public async Task<ResultadoCuentaDto> RegistrarCargoYPagoInicialOrdenAsync(
        Guid clienteId,
        Guid ordenServicioId,
        decimal totalCotizado,
        decimal pagoInicial,
        string metodoPago,
        string? referencia,
        int registradoPorUsuarioId,
        string? numeroOrden = null,
        CancellationToken cancellationToken = default)
    {
        var errores = new List<string>();
        if (totalCotizado <= 0) errores.Add("El total cotizado debe ser mayor que 0.");
        if (pagoInicial <= 0) errores.Add("El pago inicial debe ser mayor que 0.");
        if (pagoInicial < Math.Round(totalCotizado * 0.5m, 2))
        {
            errores.Add("El pago inicial debe ser al menos el 50% del total cotizado.");
        }
        if (string.IsNullOrWhiteSpace(metodoPago)) errores.Add("El método de pago del inicial es obligatorio.");

        var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == clienteId, cancellationToken);
        if (cliente is null || !cliente.Activo) errores.Add("El cliente no existe o está inactivo.");
        if (errores.Count > 0) return new ResultadoCuentaDto(errores);

        await using var transaccion = await db.Database.BeginTransactionAsync(cancellationToken);
        var ahora = DateTimeOffset.UtcNow;
        db.MovimientosCuentaCliente.Add(new MovimientoCuentaCliente
        {
            TipoMovimiento = TipoMovimientoCuenta.CARGO,
            Monto = totalCotizado,
            OcurridoEn = ahora,
            ClienteId = clienteId,
            OrdenServicioId = ordenServicioId,
            RegistradoPorUsuarioId = registradoPorUsuarioId
        });
        db.MovimientosCuentaCliente.Add(new MovimientoCuentaCliente
        {
            TipoMovimiento = TipoMovimientoCuenta.PAGO,
            Monto = pagoInicial,
            MetodoPago = metodoPago.Trim(),
            Referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim(),
            OcurridoEn = ahora,
            Notas = $"Pago inicial de la orden {numeroOrden ?? ordenServicioId.ToString()}",
            ClienteId = clienteId,
            RegistradoPorUsuarioId = registradoPorUsuarioId
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return new ResultadoCuentaDto([]);
    }

    public async Task<ResultadoCuentaDto> AjustarCargoOrdenAsync(
        Guid ordenServicioId,
        decimal montoRetenido,
        string notas,
        CancellationToken cancellationToken = default)
    {
        if (montoRetenido < 0) return new ResultadoCuentaDto(["El monto retenido no puede ser negativo."]);

        var cargo = await db.MovimientosCuentaCliente.FirstOrDefaultAsync(
            m => m.OrdenServicioId == ordenServicioId && m.TipoMovimiento == TipoMovimientoCuenta.CARGO,
            cancellationToken);
        if (cargo is null) return new ResultadoCuentaDto(["La orden no tiene un cargo registrado en la cuenta del cliente."]);

        if (montoRetenido == 0)
        {
            db.MovimientosCuentaCliente.Remove(cargo);
        }
        else
        {
            cargo.Monto = montoRetenido;
            cargo.Notas = string.IsNullOrWhiteSpace(cargo.Notas) ? notas : $"{cargo.Notas} | {notas}";
        }

        await db.SaveChangesAsync(cancellationToken);
        return new ResultadoCuentaDto([]);
    }

    public async Task<ResultadoCuentaDto> RegistrarCargoVentaCreditoAsync(
        Guid clienteId,
        Guid movimientoInventarioId,
        decimal monto,
        int registradoPorUsuarioId,
        IDbContextTransaction? transaccion = null,
        CancellationToken cancellationToken = default)
    {
        var errores = new List<string>();
        if (monto <= 0) errores.Add("El monto del cargo debe ser mayor que 0.");
        if (movimientoInventarioId == Guid.Empty) errores.Add("La venta que origina el cargo es obligatoria.");

        var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == clienteId, cancellationToken);
        if (cliente is null || !cliente.Activo) errores.Add("El cliente no existe o está inactivo.");
        if (errores.Count > 0) return new ResultadoCuentaDto(errores);

        if (transaccion is not null)
        {
            db.Database.SetDbConnection(transaccion.GetDbTransaction().Connection!, contextOwnsConnection: false);
            await db.Database.UseTransactionAsync(transaccion.GetDbTransaction(), cancellationToken);
        }

        db.MovimientosCuentaCliente.Add(new MovimientoCuentaCliente
        {
            TipoMovimiento = TipoMovimientoCuenta.CARGO,
            Monto = monto,
            OcurridoEn = DateTimeOffset.UtcNow,
            ClienteId = clienteId,
            MovimientoInventarioId = movimientoInventarioId,
            RegistradoPorUsuarioId = registradoPorUsuarioId
        });
        await db.SaveChangesAsync(cancellationToken);
        return new ResultadoCuentaDto([]);
    }

    private static ClienteResumenDto Mapear(Entities.Cliente cliente) =>
        new(cliente.Id, cliente.Nombre, cliente.Apellido, cliente.Correo, cliente.Telefono, cliente.Activo);
}
