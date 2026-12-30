using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDDJ.Web.Infrastructure.Persistence.Integracion.Migrations
{
    /// <inheritdoc />
    public partial class EliminarAsignacionOrdenServicio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER TABLE personalizacion.orden_servicio " +
                "DROP CONSTRAINT IF EXISTS \"fk_orden_servicio_asignado_a_usuario_id\";");
            migrationBuilder.Sql(
                "DROP INDEX IF EXISTS personalizacion.\"IX_orden_servicio_asignado_a_usuario_id\";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "CREATE INDEX IF NOT EXISTS personalizacion.\"IX_orden_servicio_asignado_a_usuario_id\" " +
                "ON personalizacion.orden_servicio (asignado_a_usuario_id);");
            migrationBuilder.Sql(
                "ALTER TABLE personalizacion.orden_servicio " +
                "ADD CONSTRAINT \"fk_orden_servicio_asignado_a_usuario_id\" " +
                "FOREIGN KEY (asignado_a_usuario_id) REFERENCES acceso.usuario (id) ON DELETE RESTRICT;");
        }
    }
}
