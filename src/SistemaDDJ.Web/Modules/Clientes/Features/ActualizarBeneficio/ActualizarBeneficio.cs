using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Clientes.Data;
using RegistrarCommand = SistemaDDJ.Web.Modules.Clientes.Features.RegistrarBeneficio.RegistrarBeneficio.Command;

namespace SistemaDDJ.Web.Modules.Clientes.Features.ActualizarBeneficio;

public static class ActualizarBeneficio
{
    public sealed record Command(int BeneficioId, string Nombre, string? Descripcion, int CostoPuntos);

    public sealed record Resultado(IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(ClientesDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var errores = DatosBeneficio.Validar(
                new RegistrarCommand(comando.Nombre, comando.Descripcion, comando.CostoPuntos));
            if (errores.Count > 0) return new Resultado(errores);

            var beneficio = await db.BeneficiosFidelidad
                .FirstOrDefaultAsync(b => b.Id == comando.BeneficioId, cancellationToken);
            if (beneficio is null) return new Resultado(["El beneficio no existe."]);

            beneficio.Nombre = comando.Nombre.Trim();
            beneficio.Descripcion = DatosBeneficio.Normalizar(comando.Descripcion);
            beneficio.CostoPuntos = comando.CostoPuntos;
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado([]);
        }
    }
}
