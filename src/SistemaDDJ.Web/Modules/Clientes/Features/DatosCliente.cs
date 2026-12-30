using RegistrarCommand = SistemaDDJ.Web.Modules.Clientes.Features.RegistrarCliente.RegistrarCliente.Command;

namespace SistemaDDJ.Web.Modules.Clientes.Features;

internal static class DatosCliente
{
    public static List<string> Validar(RegistrarCommand comando)
    {
        var errores = new List<string>();
        if (string.IsNullOrWhiteSpace(comando.Nombre)) errores.Add("El nombre del cliente es obligatorio.");
        else if (comando.Nombre.Trim().Length > 100) errores.Add("El nombre no puede superar 100 caracteres.");
        if (comando.Apellido?.Trim().Length > 100) errores.Add("El apellido no puede superar 100 caracteres.");
        if (comando.Correo?.Trim().Length > 255) errores.Add("El correo no puede superar 255 caracteres.");
        if (comando.Telefono?.Trim().Length > 30) errores.Add("El teléfono no puede superar 30 caracteres.");
        return errores;
    }

    public static string? Normalizar(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
