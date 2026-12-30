using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Clientes.Data;
using RegistrarCommand = SistemaDDJ.Web.Modules.Clientes.Features.RegistrarCliente.RegistrarCliente.Command;

namespace SistemaDDJ.Web.Modules.Clientes.Features.ActualizarCliente;

public static class ActualizarCliente
{
    public sealed record Command(Guid ClienteId, string Nombre, string? Apellido, string? Correo, string? Telefono);

    public sealed record Resultado(IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(ClientesDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var errores = DatosCliente.Validar(
                new RegistrarCommand(comando.Nombre, comando.Apellido, comando.Correo, comando.Telefono));
            if (errores.Count > 0) return new Resultado(errores);

            var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == comando.ClienteId, cancellationToken);
            if (cliente is null) return new Resultado(["El cliente no existe."]);

            cliente.Nombre = comando.Nombre.Trim();
            cliente.Apellido = DatosCliente.Normalizar(comando.Apellido);
            cliente.Correo = DatosCliente.Normalizar(comando.Correo);
            cliente.Telefono = DatosCliente.Normalizar(comando.Telefono);
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado([]);
        }
    }
}
