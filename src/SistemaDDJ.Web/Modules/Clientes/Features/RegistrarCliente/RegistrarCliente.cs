using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;

namespace SistemaDDJ.Web.Modules.Clientes.Features.RegistrarCliente;

public static class RegistrarCliente
{
    public sealed record Command(string Nombre, string? Apellido, string? Correo, string? Telefono);

    public sealed record Resultado(Guid? ClienteId, IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(ClientesDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var errores = DatosCliente.Validar(comando);
            if (errores.Count > 0) return new Resultado(null, errores);

            var cliente = new Cliente
            {
                Nombre = comando.Nombre.Trim(),
                Apellido = DatosCliente.Normalizar(comando.Apellido),
                Correo = DatosCliente.Normalizar(comando.Correo),
                Telefono = DatosCliente.Normalizar(comando.Telefono),
                Activo = true,
                CreadoEn = DateTimeOffset.UtcNow
            };
            db.Clientes.Add(cliente);
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado(cliente.Id, []);
        }
    }
}
