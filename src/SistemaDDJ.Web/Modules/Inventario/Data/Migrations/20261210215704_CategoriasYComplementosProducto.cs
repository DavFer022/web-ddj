using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SistemaDDJ.Web.Modules.Inventario.Data.Migrations
{
    /// <inheritdoc />
    public partial class CategoriasYComplementosProducto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "color_id",
                schema: "inventario",
                table: "producto",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "descripcion",
                schema: "inventario",
                table: "producto",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "genero_id",
                schema: "inventario",
                table: "producto",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "marca_id",
                schema: "inventario",
                table: "producto",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "talla_id",
                schema: "inventario",
                table: "producto",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "categoria_padre_id",
                schema: "inventario",
                table: "categoria_articulo",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "color_producto",
                schema: "inventario",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_color_producto", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "genero_producto",
                schema: "inventario",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_genero_producto", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "marca_producto",
                schema: "inventario",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_marca_producto", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "talla_producto",
                schema: "inventario",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nombre = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_talla_producto", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_producto_color_id",
                schema: "inventario",
                table: "producto",
                column: "color_id");

            migrationBuilder.CreateIndex(
                name: "IX_producto_genero_id",
                schema: "inventario",
                table: "producto",
                column: "genero_id");

            migrationBuilder.CreateIndex(
                name: "IX_producto_marca_id",
                schema: "inventario",
                table: "producto",
                column: "marca_id");

            migrationBuilder.CreateIndex(
                name: "IX_producto_talla_id",
                schema: "inventario",
                table: "producto",
                column: "talla_id");

            migrationBuilder.CreateIndex(
                name: "IX_categoria_articulo_categoria_padre_id",
                schema: "inventario",
                table: "categoria_articulo",
                column: "categoria_padre_id");

            migrationBuilder.CreateIndex(
                name: "IX_color_producto_nombre",
                schema: "inventario",
                table: "color_producto",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_genero_producto_nombre",
                schema: "inventario",
                table: "genero_producto",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_marca_producto_nombre",
                schema: "inventario",
                table: "marca_producto",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_talla_producto_nombre",
                schema: "inventario",
                table: "talla_producto",
                column: "nombre",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_categoria_articulo_categoria_articulo_categoria_padre_id",
                schema: "inventario",
                table: "categoria_articulo",
                column: "categoria_padre_id",
                principalSchema: "inventario",
                principalTable: "categoria_articulo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_producto_color_producto_color_id",
                schema: "inventario",
                table: "producto",
                column: "color_id",
                principalSchema: "inventario",
                principalTable: "color_producto",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_producto_genero_producto_genero_id",
                schema: "inventario",
                table: "producto",
                column: "genero_id",
                principalSchema: "inventario",
                principalTable: "genero_producto",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_producto_marca_producto_marca_id",
                schema: "inventario",
                table: "producto",
                column: "marca_id",
                principalSchema: "inventario",
                principalTable: "marca_producto",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_producto_talla_producto_talla_id",
                schema: "inventario",
                table: "producto",
                column: "talla_id",
                principalSchema: "inventario",
                principalTable: "talla_producto",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_categoria_articulo_categoria_articulo_categoria_padre_id",
                schema: "inventario",
                table: "categoria_articulo");

            migrationBuilder.DropForeignKey(
                name: "FK_producto_color_producto_color_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropForeignKey(
                name: "FK_producto_genero_producto_genero_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropForeignKey(
                name: "FK_producto_marca_producto_marca_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropForeignKey(
                name: "FK_producto_talla_producto_talla_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropTable(
                name: "color_producto",
                schema: "inventario");

            migrationBuilder.DropTable(
                name: "genero_producto",
                schema: "inventario");

            migrationBuilder.DropTable(
                name: "marca_producto",
                schema: "inventario");

            migrationBuilder.DropTable(
                name: "talla_producto",
                schema: "inventario");

            migrationBuilder.DropIndex(
                name: "IX_producto_color_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropIndex(
                name: "IX_producto_genero_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropIndex(
                name: "IX_producto_marca_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropIndex(
                name: "IX_producto_talla_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropIndex(
                name: "IX_categoria_articulo_categoria_padre_id",
                schema: "inventario",
                table: "categoria_articulo");

            migrationBuilder.DropColumn(
                name: "color_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropColumn(
                name: "descripcion",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropColumn(
                name: "genero_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropColumn(
                name: "marca_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropColumn(
                name: "talla_id",
                schema: "inventario",
                table: "producto");

            migrationBuilder.DropColumn(
                name: "categoria_padre_id",
                schema: "inventario",
                table: "categoria_articulo");
        }
    }
}
