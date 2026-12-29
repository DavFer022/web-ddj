using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Clientes.Data;

namespace SistemaDDJ.Web.Modules.Clientes.Features.CambiarEstadoCliente;

public static class CambiarEstadoCliente
{
    public sealed record Command(Guid ClienteId, bool Activo);

    public sealed record Resultado(IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(ClientesDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == comando.ClienteId, cancellationToken);
            if (cliente is null) return new Resultado(["El cliente no existe."]);

            // Baja lógica: el historial de movimientos y el vínculo con otras tablas se conservan.
            cliente.Activo = comando.Activo;
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado([]);
        }
    }
}
