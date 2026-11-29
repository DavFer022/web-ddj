using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDDJ.Web.Modules.Personalizacion.Data.Migrations
{
    /// <inheritdoc />
    public partial class ActualizarDetalleOrdenServicio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER TABLE personalizacion.orden_servicio " +
                "DROP COLUMN IF EXISTS asignado_a_usuario_id;");

            migrationBuilder.AddColumn<string>(
                name: "articulo",
                schema: "personalizacion",
                table: "detalle_orden_servicio",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "es_aportado_por_cliente",
                schema: "personalizacion",
                table: "detalle_orden_servicio",
                type: "boolean",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "articulo",
                schema: "personalizacion",
                table: "detalle_orden_servicio");

            migrationBuilder.DropColumn(
                name: "es_aportado_por_cliente",
                schema: "personalizacion",
                table: "detalle_orden_servicio");

            migrationBuilder.AddColumn<int>(
                name: "asignado_a_usuario_id",
                schema: "personalizacion",
                table: "orden_servicio",
                type: "integer",
                nullable: true);
        }
    }
}
