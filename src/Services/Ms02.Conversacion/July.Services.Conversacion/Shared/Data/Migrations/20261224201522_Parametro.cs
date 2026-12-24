using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Conversaciones.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Parametro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PARAMETRO",
                schema: "MS02",
                columns: table => new
                {
                    ID_PARAMETRO = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CLAVE = table.Column<string>(type: "NVARCHAR2(60)", maxLength: 60, nullable: false),
                    VALOR = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    VERSION = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    VIGENTE = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    PUBLICADO_POR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PUBLICADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    APROBADO_POR = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PARAMETRO", x => x.ID_PARAMETRO);
                    table.CheckConstraint("CK_PARAMETRO_APROBADO", "VIGENTE = 0 OR APROBADO_POR IS NOT NULL");
                    table.CheckConstraint("CK_PARAMETRO_DOS_PERSONAS", "APROBADO_POR <> PUBLICADO_POR");
                }
            );

            migrationBuilder.CreateIndex(
                name: "UQ_PARAMETRO_VERSION",
                schema: "MS02",
                table: "PARAMETRO",
                columns: new[] { "CLAVE", "VERSION" },
                unique: true
            );

            // Una sola vigente por clave: el índice parcial de DAT-02.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX MS02.UX_PARAMETRO_VIGENTE ON MS02.PARAMETRO (CASE WHEN VIGENTE = 1 THEN CLAVE END)"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PARAMETRO", schema: "MS02");
        }
    }
}
