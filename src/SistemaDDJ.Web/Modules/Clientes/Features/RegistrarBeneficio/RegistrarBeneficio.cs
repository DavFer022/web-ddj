using SistemaDDJ.Web.Modules.Clientes.Data;
using SistemaDDJ.Web.Modules.Clientes.Entities;

namespace SistemaDDJ.Web.Modules.Clientes.Features.RegistrarBeneficio;

public static class RegistrarBeneficio
{
    public sealed record Command(string Nombre, string? Descripcion, int CostoPuntos);

    public sealed record Resultado(int? BeneficioId, IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(ClientesDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var errores = DatosBeneficio.Validar(comando);
            if (errores.Count > 0) return new Resultado(null, errores);

            var beneficio = new BeneficioFidelidad
            {
                Nombre = comando.Nombre.Trim(),
                Descripcion = DatosBeneficio.Normalizar(comando.Descripcion),
                CostoPuntos = comando.CostoPuntos,
                Activo = true
            };
            db.BeneficiosFidelidad.Add(beneficio);
            await db.SaveChangesAsync(cancellationToken);
            return new Resultado(beneficio.Id, []);
        }
    }
}
