using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Tests.Infrastructure;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;
using SistemaDDJ.Web.Modules.Inventario.Features.ConsultarStock;
using SistemaDDJ.Web.Modules.Inventario.Features.ImportarHojaCalculo;

namespace SistemaDDJ.Tests.Inventario;

[Collection(ColeccionInventario.Nombre)]
public sealed class ImportarHojaCalculoTests(BaseDatosPruebaInventario bd) : IAsyncLifetime
{
    private InventarioDbContext _db = null!;
    private int _usuarioId;

    public async Task InitializeAsync()
    {
        await bd.LimpiarAsync();
        _db = bd.CrearContexto();
        _usuarioId = await bd.CrearUsuarioAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public void LectorOoXml_ObtieneHojasEncabezadosYCeldasCompartidas()
    {
        using var archivo = new MemoryStream(HojaCalculoPrueba.Construir([
            new("Ropa", 2, [
                HojaCalculoPrueba.Fila(("B", "SKU"), ("C", "Tipo_Prenda"), ("E", "Talla"), ("J", "Precio_Venta")),
                HojaCalculoPrueba.Fila(("B", "BRA-0001-JOR-M"), ("C", "BRAGA"), ("E", "M"), ("J", "20.0"))
            ])
        ]));

        var hojas = LectorHojaCalculo.Leer(archivo);

        var ropa = Assert.Single(hojas);
        Assert.Equal("Ropa", ropa.Nombre);
        Assert.Equal(2, ropa.Filas.Count);
        Assert.Equal("SKU", ropa.Filas[0].Celdas["B"]);
        Assert.Equal("BRA-0001-JOR-M", ropa.Filas[1].Celdas["B"]);
        Assert.Equal("20.0", ropa.Filas[1].Celdas["J"]);
    }

    [Fact]
    public async Task ImportaTresHojas_ConservaSkuAutoCreaCatalogosYRegistraStockInicial()
    {
        await CrearBasesAsync();

        using var archivo = new MemoryStream(HojaCalculoPrueba.Construir([
            new("Ropa", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Tipo_Prenda"), ("D", "Color"), ("E", "Talla"),
                    ("F", "Marca"), ("G", "Descripcion"), ("H", "Genero"), ("J", "Precio_Venta"),
                    ("L", "Costo"), ("N", "Stock_Actual")),
                HojaCalculoPrueba.Fila(
                    ("B", "BRA-0001-JOR-M"), ("C", "Braga"), ("D", "Azul claro"), ("E", "M"),
                    ("F", "Jordan"), ("G", "Enterizo"), ("H", "F"), ("J", "20.0"), ("L", "10.0"), ("N", "2")),
                HojaCalculoPrueba.Fila(
                    ("B", "BRA-0002-JOR-M"), ("C", "Braga"), ("D", "Negro"), ("E", "M"),
                    ("F", "Jordan"), ("G", "Enterizo"), ("H", "F"), ("J", "20.0"), ("L", "10.0"), ("N", "0"))
            ]),
            new("Accesorios", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Sub_Categoría"), ("D", "Marca"), ("F", "Descripcion"),
                    ("G", "Precio_Venta"), ("I", "Costo"), ("K", "Stock_Actual")),
                HojaCalculoPrueba.Fila(
                    ("B", "MON-0001-POL-C"), ("C", "Monedero"), ("D", "Polo Club"),
                    ("F", "Doble cierre"), ("G", "45.0"), ("I", "12.0"), ("K", "3"))
            ]),
            new("Higiene", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Sub_Categoria"), ("D", "Marca_H"), ("G", "Descripcion"),
                    ("H", "Precio_Venta"), ("J", "Costo"), ("L", "Stock_Actual")),
                HojaCalculoPrueba.Fila(
                    ("B", "CRE-0001-BAT-236"), ("C", "Crema cuerpo"), ("D", "Bath & Body Works"),
                    ("G", "Dama"), ("H", "15.0"), ("J", "6.0"), ("L", "4"))
            ])
        ]));

        var resultado = await new ImportarHojaCalculo.Handler(_db, new AccesoStub(_usuarioId))
            .HandleAsync(new ImportarHojaCalculo.Command("Inventario DDJ.xlsx", LectorHojaCalculo.Leer(archivo), _usuarioId));

        Assert.True(resultado.ErroresGenerales.Count == 0, string.Join(" | ", resultado.ErroresGenerales));
        Assert.Empty(resultado.Errores);
        Assert.Equal(4, resultado.Importados);
        Assert.Equal(9, resultado.StockInicial);

        await using var verificacion = bd.CrearContexto();
        var categorias = await verificacion.CategoriasArticulo.ToListAsync();
        var articulos = await verificacion.Articulos.ToListAsync();
        Assert.Equal(4, articulos.Count);
        var bragaArticulo = Assert.Single(articulos, a => a.Codigo == "BRA-0001-JOR-M");
        Assert.Equal("Braga", bragaArticulo.Nombre);
        var bragaCategoria = Assert.Single(categorias, c => c.Id == bragaArticulo.CategoriaId);
        Assert.Equal("Braga", bragaCategoria.Nombre);
        Assert.NotNull(bragaCategoria.CategoriaPadreId);
        Assert.Contains(articulos, a => a.Codigo == "MON-0001-POL-C" && a.Nombre == "Monedero");
        Assert.Contains(articulos, a => a.Codigo == "CRE-0001-BAT-236" && a.Nombre == "Crema cuerpo");

        var productos = await verificacion.Productos.ToListAsync();
        Assert.Equal(4, productos.Count);
        var braga = Assert.Single(productos, p => p.Sku == "BRA-0001-JOR-M");
        Assert.Equal(20m, braga.PrecioVenta);
        Assert.Equal("Enterizo", braga.Descripcion);
        Assert.Equal("Jordan", (await verificacion.Marcas.SingleAsync(m => m.Id == braga.MarcaId)).Nombre);
        Assert.Equal("M", (await verificacion.Tallas.SingleAsync(t => t.Id == braga.TallaId)).Nombre);
        Assert.Equal("Azul claro", (await verificacion.Colores.SingleAsync(c => c.Id == braga.ColorId)).Nombre);
        Assert.Equal("Femenino", (await verificacion.Generos.SingleAsync(g => g.Id == braga.GeneroId)).Nombre);

        var movimiento = Assert.Single(await verificacion.MovimientosInventario.ToListAsync());
        Assert.Equal(TipoMovimientoInventario.ENTRADA, movimiento.TipoMovimiento);
        Assert.Equal(MotivoMovimientoInventario.AJUSTE, movimiento.Motivo);
        Assert.False(string.IsNullOrWhiteSpace(movimiento.Notas));
        Assert.Equal(_usuarioId, movimiento.RegistradoPorUsuarioId);

        var saldos = await SaldosInventario.ObtenerSaldosAsync(verificacion);
        Assert.Equal(2m, saldos[articulos.Single(a => a.Codigo == "BRA-0001-JOR-M").Id]);
        Assert.Equal(0m, saldos.GetValueOrDefault(articulos.Single(a => a.Codigo == "BRA-0002-JOR-M").Id));
        Assert.Equal(3m, saldos[articulos.Single(a => a.Codigo == "MON-0001-POL-C").Id]);
        Assert.Equal(4m, saldos[articulos.Single(a => a.Codigo == "CRE-0001-BAT-236").Id]);
    }

    [Fact]
    public async Task ErroresDeFila_SeReportanConHojaFilaYCambioNoBloqueanFilasValidas()
    {
        await CrearBasesAsync();

        using var archivo = new MemoryStream(HojaCalculoPrueba.Construir([
            new("Ropa", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Tipo_Prenda"), ("D", "Color"), ("E", "Talla"), ("F", "Marca"),
                    ("H", "Genero"), ("J", "Precio_Venta"), ("L", "Costo"), ("N", "Stock_Actual")),
                HojaCalculoPrueba.Fila(
                    ("B", "BRA-0001-JOR-M"), ("C", "Braga"), ("D", "Azul"), ("E", "M"), ("F", "Jordan"),
                    ("H", "F"), ("J", "20"), ("L", "10"), ("N", "1")),
                HojaCalculoPrueba.Fila(
                    ("B", "#REF!"), ("C", "Braga"), ("D", "Azul"), ("E", "M"), ("F", "Jordan"),
                    ("H", "F"), ("J", "20"), ("L", "10"), ("N", "1")),
                HojaCalculoPrueba.Fila(
                    ("B", "BRA-0003-JOR-M"), ("C", "Braga"), ("D", "Azul"), ("E", "M"), ("F", "Jordan"),
                    ("H", "F"), ("J", "0"), ("L", "10"), ("N", "1")),
                HojaCalculoPrueba.Fila(
                    ("B", "BRA-0004-JOR-M"), ("C", "Braga"), ("D", "Azul"), ("E", "M"), ("F", "Jordan"),
                    ("H", "F"), ("J", "20"), ("L", "-5"), ("N", "1")),
                HojaCalculoPrueba.Fila(
                    ("B", "BRA-0005-JOR-M"), ("C", "Braga"), ("D", "Azul"), ("E", "M"), ("F", "Jordan"),
                    ("H", "F"), ("J", "20"), ("L", "10"), ("N", "abc")),
                HojaCalculoPrueba.Fila(
                    ("B", "BRA-0001-JOR-M"), ("C", "Braga"), ("D", "Azul"), ("E", "M"), ("F", "Jordan"),
                    ("H", "F"), ("J", "20"), ("L", "10"), ("N", "1"))
            ]),
            new("Accesorios", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Sub_Categoría"), ("D", "Marca"),
                    ("G", "Precio_Venta"), ("I", "Costo"), ("K", "Stock_Actual"))
            ]),
            new("Higiene", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Sub_Categoria"), ("D", "Marca_H"),
                    ("H", "Precio_Venta"), ("J", "Costo"), ("L", "Stock_Actual"))
            ])
        ]));

        var resultado = await new ImportarHojaCalculo.Handler(_db, new AccesoStub(_usuarioId))
            .HandleAsync(new ImportarHojaCalculo.Command("con-errores.xlsx", LectorHojaCalculo.Leer(archivo), _usuarioId));

        Assert.Equal(1, resultado.Importados);
        Assert.Equal(1, resultado.OmitidosPorDuplicado);
        Assert.Equal(4, resultado.Errores.Count);
        Assert.Contains(resultado.Errores, e => e.Hoja == "Ropa" && e.Fila == 4 && e.Motivo.Contains("fórmula"));
        Assert.Contains(resultado.Errores, e => e.Hoja == "Ropa" && e.Fila == 5 && e.Motivo.Contains("Precio_Venta"));
        Assert.Contains(resultado.Errores, e => e.Hoja == "Ropa" && e.Fila == 6 && e.Motivo.Contains("Costo"));
        Assert.Contains(resultado.Errores, e => e.Hoja == "Ropa" && e.Fila == 7 && e.Motivo.Contains("Stock_Actual"));
        Assert.Equal(1, await _db.Productos.CountAsync());
    }

    [Fact]
    public async Task ImportarDosVeces_NoDuplicaArticulosNiSumaStock()
    {
        await CrearBasesAsync();

        static byte[] Archivo() => HojaCalculoPrueba.Construir([
            new("Ropa", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Tipo_Prenda"), ("D", "Color"), ("E", "Talla"), ("F", "Marca"),
                    ("H", "Genero"), ("J", "Precio_Venta"), ("L", "Costo"), ("N", "Stock_Actual")),
                HojaCalculoPrueba.Fila(
                    ("B", "BRA-0001-JOR-M"), ("C", "Braga"), ("D", "Azul"), ("E", "M"), ("F", "Jordan"),
                    ("H", "F"), ("J", "20"), ("L", "10"), ("N", "2"))
            ]),
            new("Accesorios", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Sub_Categoría"), ("D", "Marca"),
                    ("G", "Precio_Venta"), ("I", "Costo"), ("K", "Stock_Actual"))
            ]),
            new("Higiene", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Sub_Categoria"), ("D", "Marca_H"),
                    ("H", "Precio_Venta"), ("J", "Costo"), ("L", "Stock_Actual"))
            ])
        ]);

        using var primerArchivo = new MemoryStream(Archivo());
        var handler = new ImportarHojaCalculo.Handler(_db, new AccesoStub(_usuarioId));
        var primero = await handler.HandleAsync(
            new ImportarHojaCalculo.Command("inventario.xlsx", LectorHojaCalculo.Leer(primerArchivo), _usuarioId));
        Assert.Equal(1, primero.Importados);

        await using (var segundoDb = bd.CrearContexto())
        {
            using var segundoArchivo = new MemoryStream(Archivo());
            var segundo = await new ImportarHojaCalculo.Handler(segundoDb, new AccesoStub(_usuarioId))
                .HandleAsync(new ImportarHojaCalculo.Command("inventario.xlsx", LectorHojaCalculo.Leer(segundoArchivo), _usuarioId));
            Assert.Equal(0, segundo.Importados);
            Assert.Equal(1, segundo.OmitidosPorDuplicado);
            Assert.Empty(segundo.Errores);
        }

        await using var verificacion = bd.CrearContexto();
        Assert.Equal(1, await verificacion.Articulos.CountAsync());
        Assert.Equal(1, await verificacion.MovimientosInventario.CountAsync());
        var saldos = await SaldosInventario.ObtenerSaldosAsync(verificacion);
        Assert.Equal(2m, Assert.Single(saldos.Values));
    }

    [Fact]
    public async Task FaltaUnaHojaObligatoria_ReportaErrorGeneralSinEscribir()
    {
        using var archivo = new MemoryStream(HojaCalculoPrueba.Construir([
            new("Ropa", 2, [HojaCalculoPrueba.Fila(("B", "SKU"), ("C", "Tipo_Prenda"))])
        ]));

        var resultado = await new ImportarHojaCalculo.Handler(_db, new AccesoStub(_usuarioId))
            .HandleAsync(new ImportarHojaCalculo.Command("incompleto.xlsx", LectorHojaCalculo.Leer(archivo), _usuarioId));

        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.ErroresGenerales, e => e.Contains("Higiene"));
        Assert.Equal(0, await _db.Articulos.CountAsync());
    }

    [Fact]
    public async Task CostoVacio_SeImportaComoCero()
    {
        await CrearBasesAsync();

        using var archivo = new MemoryStream(HojaCalculoPrueba.Construir([
            new("Ropa", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Tipo_Prenda"), ("D", "Color"), ("E", "Talla"),
                    ("F", "Marca"), ("H", "Genero"), ("J", "Precio_Venta"), ("L", "Costo"),
                    ("N", "Stock_Actual")),
                HojaCalculoPrueba.Fila(
                    ("B", "BRA-0001-JOR-M"), ("C", "Braga"), ("E", "M"), ("D", "Azul"),
                    ("H", "F"), ("J", "20"), ("N", "1"))
            ]),
            new("Accesorios", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Sub_Categoría"), ("D", "Marca"),
                    ("G", "Precio_Venta"), ("I", "Costo"), ("K", "Stock_Actual"))
            ]),
            new("Higiene", 2, [
                HojaCalculoPrueba.Fila(
                    ("B", "SKU"), ("C", "Sub_Categoria"), ("D", "Marca_H"),
                    ("H", "Precio_Venta"), ("J", "Costo"), ("L", "Stock_Actual"))
            ])
        ]));

        var resultado = await new ImportarHojaCalculo.Handler(_db, new AccesoStub(_usuarioId))
            .HandleAsync(new ImportarHojaCalculo.Command("sin-costo.xlsx", LectorHojaCalculo.Leer(archivo), _usuarioId));

        Assert.True(resultado.ErroresGenerales.Count == 0, string.Join(" | ", resultado.ErroresGenerales));
        Assert.Empty(resultado.Errores);
        Assert.Equal(1, resultado.Importados);
        Assert.Equal(0m, (await _db.Articulos.SingleAsync()).CostoUnitario);
    }

    [Fact]
    public async Task ValidarLibroInventarioDdJ_ImportaFilasValidasYReportaErrores()
    {
        await CrearBasesAsync();
        const string ruta = @"C:\Users\Dell\Downloads\Inventario DDJ.xlsx";

        using var archivo = File.OpenRead(ruta);
        var hojas = LectorHojaCalculo.Leer(archivo);
        var resultado = await new ImportarHojaCalculo.Handler(_db, new AccesoStub(_usuarioId))
            .HandleAsync(new ImportarHojaCalculo.Command(Path.GetFileName(ruta), hojas, _usuarioId));
        var detalleErrores = string.Join(" | ", resultado.Errores.Select(e => $"{e.Hoja} fila {e.Fila}: {e.Motivo}"));

        Assert.True(
            resultado.Importados == 263 &&
            resultado.Errores.Count == 1 &&
            resultado.ErroresGenerales.Count == 0 &&
            resultado.Errores[0].Hoja == "Ropa" &&
            resultado.Errores[0].Fila == 211,
            $"Importados: {resultado.Importados}; errores: {resultado.Errores.Count}; " +
            $"errores generales: {string.Join(" | ", resultado.ErroresGenerales)}; {detalleErrores}");
    }

    private async Task CrearBasesAsync()
    {
        foreach (var nombre in new[] { "Ropa", "Accesorios", "Higiene" })
        {
            _db.CategoriasArticulo.Add(new CategoriaArticulo
            {
                Nombre = nombre,
                Tipo = ArticuloTipo.PRODUCTO
            });
        }

        await _db.SaveChangesAsync();
    }

    private sealed class AccesoStub(int usuarioId) : SistemaDDJ.Web.Modules.Acceso.PublicApi.IAccesoPublicApi
    {
        public Task<bool> EstaActivoAsync(int id, CancellationToken _ = default) =>
            Task.FromResult(id == usuarioId);

        public Task<bool> TieneAlgunRolAsync(int id, IReadOnlyCollection<string> roles, CancellationToken _ = default) =>
            Task.FromResult(id == usuarioId);

        public Task<SistemaDDJ.Web.Modules.Acceso.PublicApi.UsuarioDto?> ObtenerUsuarioActualAsync(CancellationToken _ = default) =>
            Task.FromResult<SistemaDDJ.Web.Modules.Acceso.PublicApi.UsuarioDto?>(null);

        public Task<IReadOnlyList<SistemaDDJ.Web.Modules.Acceso.PublicApi.UsuarioDto>> ListarUsuariosActivosAsync(CancellationToken _ = default) =>
            Task.FromResult<IReadOnlyList<SistemaDDJ.Web.Modules.Acceso.PublicApi.UsuarioDto>>([]);
    }
}

internal sealed record HojaPrueba(string Nombre, int FilaEncabezado, IReadOnlyList<string[]> CeldasPorFila);

internal static class HojaCalculoPrueba
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string Content = "http://schemas.openxmlformats.org/package/2006/content-types";

    public static string[] Fila(params (string Columna, string Valor)[] celdas) =>
        celdas.SelectMany(celda => new[] { celda.Columna, celda.Valor }).ToArray();

    public static byte[] Construir(IReadOnlyList<HojaPrueba> hojas)
    {
        var shared = new List<string>();
        var indice = new Dictionary<string, int>(StringComparer.Ordinal);
        int IdDe(string texto)
        {
            if (!indice.TryGetValue(texto, out var id))
            {
                id = shared.Count;
                shared.Add(texto);
                indice[texto] = id;
            }
            return id;
        }

        using var paquete = new MemoryStream();
        using (var zip = new ZipArchive(paquete, ZipArchiveMode.Create, leaveOpen: true))
        {
            Escribir(zip, "[Content_Types].xml",
                $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                $"<Types xmlns=\"{Content}\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/sharedStrings.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sharedStrings+xml\"/>" +
                string.Concat(hojas.Select((_, i) =>
                    $"<Override PartName=\"/xl/worksheets/sheet{i + 1}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>")) +
                "</Types>");

            Escribir(zip, "_rels/.rels",
                $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                $"<Relationships xmlns=\"{PkgRel}\">" +
                $"<Relationship Id=\"rId1\" Type=\"{Rel}/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                "</Relationships>");

            Escribir(zip, "xl/workbook.xml",
                $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                $"<workbook xmlns=\"{Main}\" xmlns:r=\"{Rel}\"><sheets>" +
                string.Concat(hojas.Select((h, i) =>
                    $"<sheet name=\"{System.Security.SecurityElement.Escape(h.Nombre)}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>")) +
                "</sheets></workbook>");

            Escribir(zip, "xl/_rels/workbook.xml.rels",
                $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                $"<Relationships xmlns=\"{PkgRel}\">" +
                string.Concat(hojas.Select((_, i) =>
                    $"<Relationship Id=\"rId{i + 1}\" Type=\"{Rel}/worksheet\" Target=\"worksheets/sheet{i + 1}.xml\"/>")) +
                $"<Relationship Id=\"rId{hojas.Count + 1}\" Type=\"{Rel}/sharedStrings\" Target=\"sharedStrings.xml\"/>" +
                "</Relationships>");

            foreach (var valor in hojas.SelectMany(h => h.CeldasPorFila).SelectMany(f => f).Where((_, i) => i % 2 == 1))
            {
                if (!decimal.TryParse(valor, System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out _)
                    || valor.StartsWith('#'))
                {
                    IdDe(valor);
                }
            }

            Escribir(zip, "xl/sharedStrings.xml",
                $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                $"<sst xmlns=\"{Main}\" count=\"{shared.Count}\" uniqueCount=\"{shared.Count}\">" +
                string.Concat(shared.Select(s =>
                    $"<si><t xml:space=\"preserve\">{System.Security.SecurityElement.Escape(s)}</t></si>")) +
                "</sst>");

            for (var i = 0; i < hojas.Count; i++)
            {
                var hoja = hojas[i];
                var filas = new StringBuilder();
                var numeroFila = hoja.FilaEncabezado;
                foreach (var celdas in hoja.CeldasPorFila)
                {
                    filas.Append($"<row r=\"{numeroFila}\">");
                    for (var posicion = 0; posicion < celdas.Length; posicion += 2)
                    {
                        var referencia = $"{celdas[posicion]}{numeroFila}";
                        var valor = celdas[posicion + 1];
                        if (decimal.TryParse(valor, System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture, out _)
                            && !valor.StartsWith('#'))
                        {
                            filas.Append($"<c r=\"{referencia}\"><v>{valor}</v></c>");
                        }
                        else
                        {
                            filas.Append($"<c r=\"{referencia}\" t=\"s\"><v>{IdDe(valor)}</v></c>");
                        }
                    }

                    filas.Append("</row>");
                    numeroFila++;
                }

                Escribir(zip, $"xl/worksheets/sheet{i + 1}.xml",
                    $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                    $"<worksheet xmlns=\"{Main}\"><sheetData>{filas}</sheetData></worksheet>");
            }
        }

        return paquete.ToArray();
    }

    private static void Escribir(ZipArchive zip, string ruta, string contenido)
    {
        using var entrada = zip.CreateEntry(ruta).Open();
        using var escritor = new StreamWriter(entrada, new UTF8Encoding(false));
        escritor.Write(contenido);
    }
}
