using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDDJ.Web.Modules.Inventario.Data.Migrations
{
    /// <inheritdoc />
    public partial class TipoCategoriaArticulo : Migration
    {
        // Migración idempotente: la columna tipo pudo haberse movido manualmente en algunas bases.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $migracion$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                                   WHERE table_schema = 'inventario' AND table_name = 'categoria_articulo' AND column_name = 'tipo') THEN
                        ALTER TABLE inventario.categoria_articulo ADD COLUMN tipo varchar(20);
                    END IF;

                    IF EXISTS (SELECT 1 FROM information_schema.columns
                               WHERE table_schema = 'inventario' AND table_name = 'articulo' AND column_name = 'tipo') THEN
                        EXECUTE 'UPDATE inventario.categoria_articulo c
                                 SET tipo = CASE WHEN EXISTS (SELECT 1 FROM inventario.articulo a
                                                              WHERE a.categoria_id = c.id AND a.tipo = ''INSUMO'')
                                                 THEN ''INSUMO'' ELSE ''PRODUCTO'' END
                                 WHERE c.tipo IS NULL';
                    END IF;

                    UPDATE inventario.categoria_articulo SET tipo = 'PRODUCTO' WHERE tipo IS NULL;
                    ALTER TABLE inventario.categoria_articulo ALTER COLUMN tipo TYPE varchar(20);
                    ALTER TABLE inventario.categoria_articulo ALTER COLUMN tipo SET NOT NULL;

                    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_categoria_articulo_tipo') THEN
                        ALTER TABLE inventario.categoria_articulo
                            ADD CONSTRAINT ck_categoria_articulo_tipo CHECK (tipo IN ('PRODUCTO', 'INSUMO'));
                    END IF;

                    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_articulo_tipo') THEN
                        ALTER TABLE inventario.articulo DROP CONSTRAINT ck_articulo_tipo;
                    END IF;

                    ALTER TABLE inventario.articulo DROP COLUMN IF EXISTS tipo;
                END $migracion$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $migracion$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                                   WHERE table_schema = 'inventario' AND table_name = 'articulo' AND column_name = 'tipo') THEN
                        ALTER TABLE inventario.articulo ADD COLUMN tipo varchar(20);
                        EXECUTE 'UPDATE inventario.articulo a
                                 SET tipo = COALESCE((SELECT c.tipo FROM inventario.categoria_articulo c WHERE c.id = a.categoria_id), ''PRODUCTO'')';
                        ALTER TABLE inventario.articulo ALTER COLUMN tipo SET NOT NULL;
                    END IF;

                    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_articulo_tipo') THEN
                        ALTER TABLE inventario.articulo
                            ADD CONSTRAINT ck_articulo_tipo CHECK (tipo IN ('PRODUCTO', 'INSUMO'));
                    END IF;

                    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_categoria_articulo_tipo') THEN
                        ALTER TABLE inventario.categoria_articulo DROP CONSTRAINT ck_categoria_articulo_tipo;
                    END IF;

                    ALTER TABLE inventario.categoria_articulo DROP COLUMN IF EXISTS tipo;
                END $migracion$;
                """);
        }
    }
}
