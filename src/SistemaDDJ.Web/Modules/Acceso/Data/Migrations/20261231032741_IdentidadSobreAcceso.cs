using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SistemaDDJ.Web.Modules.Acceso.Data.Migrations
{
    /// <inheritdoc />
    public partial class IdentidadSobreAcceso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_usuario_correo",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropIndex(
                name: "IX_rol_nombre",
                schema: "acceso",
                table: "rol");

            migrationBuilder.AddColumn<int>(
                name: "access_failed_count",
                schema: "acceso",
                table: "usuario",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "concurrency_stamp",
                schema: "acceso",
                table: "usuario",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "correo_normalizado",
                schema: "acceso",
                table: "usuario",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "email_confirmed",
                schema: "acceso",
                table: "usuario",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "lockout_enabled",
                schema: "acceso",
                table: "usuario",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "lockout_end",
                schema: "acceso",
                table: "usuario",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "normalized_user_name",
                schema: "acceso",
                table: "usuario",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "password_hash",
                schema: "acceso",
                table: "usuario",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "phone_number",
                schema: "acceso",
                table: "usuario",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "phone_number_confirmed",
                schema: "acceso",
                table: "usuario",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "security_stamp",
                schema: "acceso",
                table: "usuario",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "two_factor_enabled",
                schema: "acceso",
                table: "usuario",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "user_name",
                schema: "acceso",
                table: "usuario",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "concurrency_stamp",
                schema: "acceso",
                table: "rol",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "normalized_name",
                schema: "acceso",
                table: "rol",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            //Backfill de filas existentes: conserva IDs, correos y relaciones con otros esquemas.
            //Los usuarios previos no tienen contraseña hasta que un Admin la restablezca.
            migrationBuilder.Sql(
                "UPDATE acceso.rol SET normalized_name = UPPER(nombre), " +
                "concurrency_stamp = 'ddj-rol-' || id::text WHERE normalized_name IS NULL;");
            migrationBuilder.Sql(
                "UPDATE acceso.usuario SET user_name = correo, normalized_user_name = UPPER(correo), " +
                "correo_normalizado = UPPER(correo), security_stamp = gen_random_uuid()::text, " +
                "concurrency_stamp = gen_random_uuid()::text WHERE user_name IS NULL;");

            migrationBuilder.CreateTable(
                name: "rol_claim",
                schema: "acceso",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    role_id = table.Column<int>(type: "integer", nullable: false),
                    claim_type = table.Column<string>(type: "text", nullable: true),
                    claim_value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rol_claim", x => x.id);
                    table.ForeignKey(
                        name: "FK_rol_claim_rol_role_id",
                        column: x => x.role_id,
                        principalSchema: "acceso",
                        principalTable: "rol",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "usuario_claim",
                schema: "acceso",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    claim_type = table.Column<string>(type: "text", nullable: true),
                    claim_value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuario_claim", x => x.id);
                    table.ForeignKey(
                        name: "FK_usuario_claim_usuario_user_id",
                        column: x => x.user_id,
                        principalSchema: "acceso",
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "usuario_login",
                schema: "acceso",
                columns: table => new
                {
                    login_provider = table.Column<string>(type: "text", nullable: false),
                    provider_key = table.Column<string>(type: "text", nullable: false),
                    provider_display_name = table.Column<string>(type: "text", nullable: true),
                    user_id = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuario_login", x => new { x.login_provider, x.provider_key });
                    table.ForeignKey(
                        name: "FK_usuario_login_usuario_user_id",
                        column: x => x.user_id,
                        principalSchema: "acceso",
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "usuario_token",
                schema: "acceso",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    login_provider = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuario_token", x => new { x.user_id, x.login_provider, x.name });
                    table.ForeignKey(
                        name: "FK_usuario_token_usuario_user_id",
                        column: x => x.user_id,
                        principalSchema: "acceso",
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                schema: "acceso",
                table: "rol",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "concurrency_stamp", "normalized_name" },
                values: new object[] { "ddj-rol-admin", "ADMIN" });

            migrationBuilder.UpdateData(
                schema: "acceso",
                table: "rol",
                keyColumn: "id",
                keyValue: 2,
                columns: new[] { "concurrency_stamp", "normalized_name" },
                values: new object[] { "ddj-rol-trabajador", "TRABAJADOR" });

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                schema: "acceso",
                table: "usuario",
                column: "normalized_user_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "usuario_correo_normalizado_idx",
                schema: "acceso",
                table: "usuario",
                column: "correo_normalizado",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "rol_normalized_name_idx",
                schema: "acceso",
                table: "rol",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_rol_claim_role_id",
                schema: "acceso",
                table: "rol_claim",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "IX_usuario_claim_user_id",
                schema: "acceso",
                table: "usuario_claim",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_usuario_login_user_id",
                schema: "acceso",
                table: "usuario_login",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "rol_claim",
                schema: "acceso");

            migrationBuilder.DropTable(
                name: "usuario_claim",
                schema: "acceso");

            migrationBuilder.DropTable(
                name: "usuario_login",
                schema: "acceso");

            migrationBuilder.DropTable(
                name: "usuario_token",
                schema: "acceso");

            migrationBuilder.DropIndex(
                name: "UserNameIndex",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropIndex(
                name: "usuario_correo_normalizado_idx",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropIndex(
                name: "rol_normalized_name_idx",
                schema: "acceso",
                table: "rol");

            migrationBuilder.DropColumn(
                name: "access_failed_count",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "concurrency_stamp",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "correo_normalizado",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "email_confirmed",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "lockout_enabled",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "lockout_end",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "normalized_user_name",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "password_hash",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "phone_number",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "phone_number_confirmed",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "security_stamp",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "two_factor_enabled",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "user_name",
                schema: "acceso",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "concurrency_stamp",
                schema: "acceso",
                table: "rol");

            migrationBuilder.DropColumn(
                name: "normalized_name",
                schema: "acceso",
                table: "rol");

            migrationBuilder.CreateIndex(
                name: "IX_usuario_correo",
                schema: "acceso",
                table: "usuario",
                column: "correo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_rol_nombre",
                schema: "acceso",
                table: "rol",
                column: "nombre",
                unique: true);
        }
    }
}
