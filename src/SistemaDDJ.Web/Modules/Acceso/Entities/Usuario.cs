using Microsoft.AspNetCore.Identity;

namespace SistemaDDJ.Web.Modules.Acceso.Entities;

public sealed class Usuario : IdentityUser<int>
{
    public string NombreVisible { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;
    public DateTimeOffset CreadoEn { get; set; }
}

public sealed class Rol : IdentityRole<int>;
