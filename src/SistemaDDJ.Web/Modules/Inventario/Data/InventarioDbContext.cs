using Microsoft.EntityFrameworkCore;
using SistemaDDJ.Web.Infrastructure.Persistence;
using SistemaDDJ.Web.Modules.Inventario.Data.Configurations;
using SistemaDDJ.Web.Modules.Inventario.Entities;

namespace SistemaDDJ.Web.Modules.Inventario.Data;

public sealed class InventarioDbContext(DbContextOptions<InventarioDbContext> options) : DbContext(options)
{
    public const string Schema = "inventario";
    public const string ReferenciaCompraSequence = "compra_proveedor_referencia_seq";

    public DbSet<CategoriaArticulo> CategoriasArticulo => Set<CategoriaArticulo>();
    public DbSet<Articulo> Articulos => Set<Articulo>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<ProductoImagen> ProductoImagenes => Set<ProductoImagen>();
    public DbSet<MarcaProducto> Marcas => Set<MarcaProducto>();
    public DbSet<TallaProducto> Tallas => Set<TallaProducto>();
    public DbSet<ColorProducto> Colores => Set<ColorProducto>();
    public DbSet<GeneroProducto> Generos => Set<GeneroProducto>();
    public DbSet<Insumo> Insumos => Set<Insumo>();
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<TelefonoProveedor> TelefonosProveedor => Set<TelefonoProveedor>();
    public DbSet<MovimientoInventario> MovimientosInventario => Set<MovimientoInventario>();
    public DbSet<DetalleMovimientoInventario> DetallesMovimientoInventario => Set<DetalleMovimientoInventario>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>(ReferenciaCompraSequence, Schema).StartsAt(1);
        modelBuilder.ApplyConfiguration(new CategoriaArticuloConfiguration());
        modelBuilder.ApplyConfiguration(new ArticuloConfiguration());
        modelBuilder.ApplyConfiguration(new ProductoConfiguration());
        modelBuilder.ApplyConfiguration(new ProductoImagenConfiguration());
        modelBuilder.ApplyConfiguration(new MarcaProductoConfiguration());
        modelBuilder.ApplyConfiguration(new TallaProductoConfiguration());
        modelBuilder.ApplyConfiguration(new ColorProductoConfiguration());
        modelBuilder.ApplyConfiguration(new GeneroProductoConfiguration());
        modelBuilder.ApplyConfiguration(new InsumoConfiguration());
        modelBuilder.ApplyConfiguration(new ProveedorConfiguration());
        modelBuilder.ApplyConfiguration(new TelefonoProveedorConfiguration());
        modelBuilder.ApplyConfiguration(new MovimientoInventarioConfiguration());
        modelBuilder.ApplyConfiguration(new DetalleMovimientoInventarioConfiguration());
        modelBuilder.ApplyModuleConventions(Schema);
    }
}
