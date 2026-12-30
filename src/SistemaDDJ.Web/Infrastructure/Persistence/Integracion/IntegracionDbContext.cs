using Microsoft.EntityFrameworkCore;

namespace SistemaDDJ.Web.Infrastructure.Persistence.Integracion;

// Sin entidades: solo aplica las claves foráneas que cruzan esquemas de módulos.
// Normalmente se migra después de los DbContext de los módulos; respeta las dependencias
// explícitas cuando una migración de módulo necesita primero retirar una FK cruzada.
public sealed class IntegracionDbContext(DbContextOptions<IntegracionDbContext> options) : DbContext(options)
{
    public const string Schema = "integracion";
}
