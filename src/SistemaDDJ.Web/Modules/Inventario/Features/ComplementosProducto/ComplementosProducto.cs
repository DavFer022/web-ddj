using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Modules.Inventario.Data;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Web.Modules.Inventario.Features.ComplementosProducto;

public enum TipoComplementoProducto
{
    MARCA,
    TALLA,
    COLOR,
    GENERO
}

public sealed record ComplementoDto(int Id, TipoComplementoProducto Tipo, string Nombre, bool Activo);

public sealed record ResultadoComplemento(IReadOnlyList<string> Errores)
{
    public bool Exitoso => Errores.Count == 0;
}

internal static class ComplementoProductoValidacion
{
    public static int Maximo(TipoComplementoProducto tipo) =>
        tipo == TipoComplementoProducto.TALLA ? 30 : 100;

    public static string Etiqueta(TipoComplementoProducto tipo) => tipo switch
    {
        TipoComplementoProducto.MARCA => "La marca",
        TipoComplementoProducto.TALLA => "La talla",
        TipoComplementoProducto.COLOR => "El color",
        _ => "El género"
    };
}

public static class ListarComplementosProducto
{
    public sealed record Consulta(bool SoloActivos = false);

    public sealed class Handler(InventarioDbContext db)
    {
        public async Task<IReadOnlyList<ComplementoDto>> HandleAsync(
            Consulta consulta, CancellationToken cancellationToken = default)
        {
            var resultado = new List<ComplementoDto>();

            var marcas = db.Marcas.AsNoTracking().AsQueryable();
            if (consulta.SoloActivos) marcas = marcas.Where(m => m.Activo);
            resultado.AddRange(await marcas
                .OrderBy(m => m.Nombre)
                .Select(m => new ComplementoDto(m.Id, TipoComplementoProducto.MARCA, m.Nombre, m.Activo))
                .ToListAsync(cancellationToken));

            var tallas = db.Tallas.AsNoTracking().AsQueryable();
            if (consulta.SoloActivos) tallas = tallas.Where(t => t.Activo);
            resultado.AddRange(await tallas
                .OrderBy(t => t.Nombre)
                .Select(t => new ComplementoDto(t.Id, TipoComplementoProducto.TALLA, t.Nombre, t.Activo))
                .ToListAsync(cancellationToken));

            var colores = db.Colores.AsNoTracking().AsQueryable();
            if (consulta.SoloActivos) colores = colores.Where(c => c.Activo);
            resultado.AddRange(await colores
                .OrderBy(c => c.Nombre)
                .Select(c => new ComplementoDto(c.Id, TipoComplementoProducto.COLOR, c.Nombre, c.Activo))
                .ToListAsync(cancellationToken));

            var generos = db.Generos.AsNoTracking().AsQueryable();
            if (consulta.SoloActivos) generos = generos.Where(g => g.Activo);
            resultado.AddRange(await generos
                .OrderBy(g => g.Nombre)
                .Select(g => new ComplementoDto(g.Id, TipoComplementoProducto.GENERO, g.Nombre, g.Activo))
                .ToListAsync(cancellationToken));

            return resultado;
        }
    }
}

public static class RegistrarComplementoProducto
{
    public sealed record Command(TipoComplementoProducto Tipo, string Nombre);

    public sealed record Resultado(int? Id, IReadOnlyList<string> Errores)
    {
        public bool Exitoso => Errores.Count == 0;
    }

    public sealed class Handler(InventarioDbContext db)
    {
        public async Task<Resultado> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var nombre = comando.Nombre.Trim();
            var errores = new List<string>();
            if (nombre.Length == 0 || nombre.Length > ComplementoProductoValidacion.Maximo(comando.Tipo))
                errores.Add($"El nombre es obligatorio y puede tener hasta {ComplementoProductoValidacion.Maximo(comando.Tipo)} caracteres.");

            var duplicado = comando.Tipo switch
            {
                TipoComplementoProducto.MARCA => await db.Marcas.AnyAsync(m => m.Nombre.ToLower() == nombre.ToLower(), cancellationToken),
                TipoComplementoProducto.TALLA => await db.Tallas.AnyAsync(t => t.Nombre.ToLower() == nombre.ToLower(), cancellationToken),
                TipoComplementoProducto.COLOR => await db.Colores.AnyAsync(c => c.Nombre.ToLower() == nombre.ToLower(), cancellationToken),
                _ => await db.Generos.AnyAsync(g => g.Nombre.ToLower() == nombre.ToLower(), cancellationToken)
            };
            if (duplicado) errores.Add("Ya existe un elemento con ese nombre.");
            if (errores.Count > 0) return new Resultado(null, errores);

            int id;
            switch (comando.Tipo)
            {
                case TipoComplementoProducto.MARCA:
                    var marca = new MarcaProducto { Nombre = nombre };
                    db.Marcas.Add(marca);
                    await db.SaveChangesAsync(cancellationToken);
                    id = marca.Id;
                    break;
                case TipoComplementoProducto.TALLA:
                    var talla = new TallaProducto { Nombre = nombre };
                    db.Tallas.Add(talla);
                    await db.SaveChangesAsync(cancellationToken);
                    id = talla.Id;
                    break;
                case TipoComplementoProducto.COLOR:
                    var color = new ColorProducto { Nombre = nombre };
                    db.Colores.Add(color);
                    await db.SaveChangesAsync(cancellationToken);
                    id = color.Id;
                    break;
                default:
                    var genero = new GeneroProducto { Nombre = nombre };
                    db.Generos.Add(genero);
                    await db.SaveChangesAsync(cancellationToken);
                    id = genero.Id;
                    break;
            }

            return new Resultado(id, []);
        }
    }
}

public static class ActualizarComplementoProducto
{
    public sealed record Command(TipoComplementoProducto Tipo, int Id, string Nombre);

    public sealed class Handler(InventarioDbContext db)
    {
        public async Task<ResultadoComplemento> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            var nombre = comando.Nombre.Trim();
            var errores = new List<string>();
            if (nombre.Length == 0 || nombre.Length > ComplementoProductoValidacion.Maximo(comando.Tipo))
                errores.Add($"El nombre es obligatorio y puede tener hasta {ComplementoProductoValidacion.Maximo(comando.Tipo)} caracteres.");

            switch (comando.Tipo)
            {
                case TipoComplementoProducto.MARCA:
                    var marca = await db.Marcas.FirstOrDefaultAsync(m => m.Id == comando.Id, cancellationToken);
                    if (marca is null) return new ResultadoComplemento(["La marca no existe."]);
                    if (await db.Marcas.AnyAsync(m => m.Id != comando.Id && m.Nombre.ToLower() == nombre.ToLower(), cancellationToken))
                        errores.Add("Ya existe una marca con ese nombre.");
                    if (errores.Count > 0) return new ResultadoComplemento(errores);
                    marca.Nombre = nombre;
                    break;
                case TipoComplementoProducto.TALLA:
                    var talla = await db.Tallas.FirstOrDefaultAsync(t => t.Id == comando.Id, cancellationToken);
                    if (talla is null) return new ResultadoComplemento(["La talla no existe."]);
                    if (await db.Tallas.AnyAsync(t => t.Id != comando.Id && t.Nombre.ToLower() == nombre.ToLower(), cancellationToken))
                        errores.Add("Ya existe una talla con ese nombre.");
                    if (errores.Count > 0) return new ResultadoComplemento(errores);
                    talla.Nombre = nombre;
                    break;
                case TipoComplementoProducto.COLOR:
                    var color = await db.Colores.FirstOrDefaultAsync(c => c.Id == comando.Id, cancellationToken);
                    if (color is null) return new ResultadoComplemento(["El color no existe."]);
                    if (await db.Colores.AnyAsync(c => c.Id != comando.Id && c.Nombre.ToLower() == nombre.ToLower(), cancellationToken))
                        errores.Add("Ya existe un color con ese nombre.");
                    if (errores.Count > 0) return new ResultadoComplemento(errores);
                    color.Nombre = nombre;
                    break;
                default:
                    var genero = await db.Generos.FirstOrDefaultAsync(g => g.Id == comando.Id, cancellationToken);
                    if (genero is null) return new ResultadoComplemento(["El género no existe."]);
                    if (await db.Generos.AnyAsync(g => g.Id != comando.Id && g.Nombre.ToLower() == nombre.ToLower(), cancellationToken))
                        errores.Add("Ya existe un género con ese nombre.");
                    if (errores.Count > 0) return new ResultadoComplemento(errores);
                    genero.Nombre = nombre;
                    break;
            }

            await db.SaveChangesAsync(cancellationToken);
            return new ResultadoComplemento([]);
        }
    }
}

public static class CambiarEstadoComplementoProducto
{
    public sealed record Command(TipoComplementoProducto Tipo, int Id, bool Activo);

    public sealed class Handler(InventarioDbContext db)
    {
        public async Task<ResultadoComplemento> HandleAsync(Command comando, CancellationToken cancellationToken = default)
        {
            switch (comando.Tipo)
            {
                case TipoComplementoProducto.MARCA:
                    var marca = await db.Marcas.FirstOrDefaultAsync(m => m.Id == comando.Id, cancellationToken);
                    if (marca is null) return new ResultadoComplemento(["La marca no existe."]);
                    marca.Activo = comando.Activo;
                    break;
                case TipoComplementoProducto.TALLA:
                    var talla = await db.Tallas.FirstOrDefaultAsync(t => t.Id == comando.Id, cancellationToken);
                    if (talla is null) return new ResultadoComplemento(["La talla no existe."]);
                    talla.Activo = comando.Activo;
                    break;
                case TipoComplementoProducto.COLOR:
                    var color = await db.Colores.FirstOrDefaultAsync(c => c.Id == comando.Id, cancellationToken);
                    if (color is null) return new ResultadoComplemento(["El color no existe."]);
                    color.Activo = comando.Activo;
                    break;
                default:
                    var genero = await db.Generos.FirstOrDefaultAsync(g => g.Id == comando.Id, cancellationToken);
                    if (genero is null) return new ResultadoComplemento(["El género no existe."]);
                    genero.Activo = comando.Activo;
                    break;
            }

            await db.SaveChangesAsync(cancellationToken);
            return new ResultadoComplemento([]);
        }
    }
}
