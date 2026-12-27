using System.IO.Compression;
using System.Xml.Linq;

namespace SistemaDDJ.Web.Modules.Inventario.Features.ImportarHojaCalculo;

public sealed record FilaHoja(int Numero, IReadOnlyDictionary<string, string> Celdas);

public sealed record HojaLeida(string Nombre, IReadOnlyList<FilaHoja> Filas);

// Lee el formato .xlsx (OOXML) con la BCL de .NET, sin dependencias de terceros.
// Conserva las celdas como texto: la validación y conversión de cada columna la hace el handler.
public static class LectorHojaCalculo
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageRel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const int MaxEntradas = 500;
    private const long MaxBytesDescomprimidos = 50L * 1024 * 1024;

    public static IReadOnlyList<HojaLeida> Leer(Stream archivo)
    {
        using var zip = new ZipArchive(archivo, ZipArchiveMode.Read, leaveOpen: true);
        if (zip.Entries.Count > MaxEntradas)
            throw new InvalidOperationException("El archivo tiene demasiadas entradas internas.");

        var entradas = zip.Entries.ToDictionary(
            e => e.FullName.Replace('\\', '/'),
            e => e,
            StringComparer.OrdinalIgnoreCase);

        if (!entradas.TryGetValue("xl/workbook.xml", out var entradaLibro))
            throw new InvalidOperationException("El archivo no es una hoja de cálculo .xlsx válida.");

        var libro = CargarXml(entradaLibro);
        var relaciones = entradas.TryGetValue("xl/_rels/workbook.xml.rels", out var entradaRelaciones)
            ? CargarXml(entradaRelaciones)
            : null;

        var cadenasCompartidas = entradas.TryGetValue("xl/sharedStrings.xml", out var entradaCadenas)
            ? LeerCadenasCompartidas(CargarXml(entradaCadenas))
            : [];

        var hojas = new List<HojaLeida>();
        var hojasDeclaradas = libro.Element(XName.Get("sheets", Main))?.Elements(XName.Get("sheet", Main)) ?? [];
        foreach (var hoja in hojasDeclaradas)
        {
            var nombre = (string?)hoja.Attribute("name") ?? string.Empty;
            var relacionId = (string?)hoja.Attribute(XName.Get("id", Rel));
            var ruta = ResolverRuta(relaciones, relacionId);
            if (ruta is null || !entradas.TryGetValue(ruta, out var entradaHoja)) continue;

            hojas.Add(new HojaLeida(nombre, LeerFilas(CargarXml(entradaHoja), cadenasCompartidas)));
        }

        if (hojas.Count == 0)
            throw new InvalidOperationException("El archivo no contiene hojas legibles.");

        return hojas;
    }

    private static List<string> LeerCadenasCompartidas(XElement documento) =>
        documento.Elements(XName.Get("si", Main))
            .Select(si => string.Concat(si.Descendants(XName.Get("t", Main)).Select(t => t.Value)))
            .ToList();

    private static List<FilaHoja> LeerFilas(XElement documento, IReadOnlyList<string> cadenasCompartidas)
    {
        var filas = new List<FilaHoja>();
        var numeroConsecutivo = 1;
        var datos = documento.Element(XName.Get("sheetData", Main));
        if (datos is null) return filas;

        foreach (var fila in datos.Elements(XName.Get("row", Main)))
        {
            var numero = int.TryParse((string?)fila.Attribute("r"), out var n) ? n : numeroConsecutivo;
            numeroConsecutivo = numero + 1;
            var celdas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var celda in fila.Elements(XName.Get("c", Main)))
            {
                var referencia = (string?)celda.Attribute("r");
                var columna = ObtenerColumna(referencia);
                if (columna is null) continue;

                var tipo = (string?)celda.Attribute("t");
                var valor = tipo switch
                {
                    "s" => LeerIndiceCompartido(celda, cadenasCompartidas),
                    "inlineStr" => string.Concat(celda.Element(XName.Get("is", Main))?
                        .Descendants(XName.Get("t", Main)).Select(t => t.Value) ?? []),
                    _ => celda.Element(XName.Get("v", Main))?.Value ?? string.Empty
                };

                celdas[columna] = valor.Trim();
            }

            if (celdas.Count > 0) filas.Add(new FilaHoja(numero, celdas));
        }

        return filas;
    }

    private static string LeerIndiceCompartido(XElement celda, IReadOnlyList<string> cadenas)
    {
        var texto = celda.Element(XName.Get("v", Main))?.Value;
        return int.TryParse(texto, out var indice) && indice >= 0 && indice < cadenas.Count
            ? cadenas[indice]
            : string.Empty;
    }

    private static string? ObtenerColumna(string? referencia)
    {
        if (string.IsNullOrWhiteSpace(referencia)) return null;
        var longitud = 0;
        while (longitud < referencia.Length && char.IsAsciiLetterUpper(referencia[longitud])) longitud++;
        return longitud == 0 ? null : referencia[..longitud];
    }

    private static string? ResolverRuta(XElement? relaciones, string? relacionId)
    {
        if (relaciones is null || string.IsNullOrWhiteSpace(relacionId)) return null;
        var relacion = relaciones.Elements(XName.Get("Relationship", PackageRel))
            .FirstOrDefault(r => (string?)r.Attribute("Id") == relacionId);
        var destino = (string?)relacion?.Attribute("Target");
        if (string.IsNullOrWhiteSpace(destino)) return null;

        destino = destino.Replace('\\', '/').TrimStart('/');
        if (destino.StartsWith("xl/", StringComparison.OrdinalIgnoreCase)) return destino;
        return "xl/" + destino;
    }

    private static XElement CargarXml(ZipArchiveEntry entrada)
    {
        using var lector = entrada.Open();
        using var memoria = new MemoryStream();
        lector.CopyTo(memoria);
        if (memoria.Length > MaxBytesDescomprimidos)
            throw new InvalidOperationException("El archivo descomprimido supera el tamaño permitido.");
        memoria.Position = 0;
        return XDocument.Load(memoria).Root
            ?? throw new InvalidOperationException("El archivo contiene un XML vacío.");
    }
}
