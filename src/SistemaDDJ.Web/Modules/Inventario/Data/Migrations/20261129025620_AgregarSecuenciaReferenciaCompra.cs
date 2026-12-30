using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaDDJ.Web.Modules.Inventario.Data.Migrations
{
    /// <inheritdoc />
    public partial class AgregarSecuenciaReferenciaCompra : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "compra_proveedor_referencia_seq",
                schema: "inventario");
            migrationBuilder.Sql(
                "DO $$ BEGIN PERFORM setval(" +
                "'inventario.compra_proveedor_referencia_seq', " +
                "COALESCE((SELECT MAX(substring(referencia FROM 5)::bigint) + 1 " +
                "FROM inventario.movimiento_inventario " +
                "WHERE motivo = 'COMPRA' AND referencia ~ '^FAC-[0-9]+$'), 1), false); " +
                "END $$;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropSequence(
                name: "compra_proveedor_referencia_seq",
                schema: "inventario");
        }
    }
}
