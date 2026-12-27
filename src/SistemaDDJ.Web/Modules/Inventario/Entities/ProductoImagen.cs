namespace SistemaDDJ.Web.Modules.Inventario.Entities;

public sealed class ProductoImagen
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public int ArticuloId { get; set; }
    public string Clave { get; set; } = string.Empty;
    public string NombreOriginal { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long TamanoBytes { get; set; }
    public int Ancho { get; set; }
    public int Alto { get; set; }
    public string HashSha256 { get; set; } = string.Empty;
    public string? TextoAlt { get; set; }
    public int Orden { get; set; }
    public bool Activo { get; set; } = true;
    public DateTimeOffset CreadoEn { get; set; } = DateTimeOffset.UtcNow;
}
