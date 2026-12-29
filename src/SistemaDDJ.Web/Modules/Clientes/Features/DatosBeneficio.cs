using RegistrarCommand = SistemaDDJ.Web.Modules.Clientes.Features.RegistrarBeneficio.RegistrarBeneficio.Command;

namespace SistemaDDJ.Web.Modules.Clientes.Features;

internal static class DatosBeneficio
{
    public static List<string> Validar(RegistrarCommand comando)
    {
        var errores = new List<string>();
        if (string.IsNullOrWhiteSpace(comando.Nombre)) errores.Add("El nombre del beneficio es obligatorio.");
        else if (comando.Nombre.Trim().Length > 100) errores.Add("El nombre no puede superar 100 caracteres.");
        if (comando.CostoPuntos <= 0) errores.Add("El costo en puntos debe ser mayor que 0.");
        return errores;
    }

    public static string? Normalizar(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
