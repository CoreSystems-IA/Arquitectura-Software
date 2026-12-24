using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Canales.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS01");

            migrationBuilder.CreateTable(
                name: "CAMPANA",
                schema: "MS01",
                columns: table => new
                {
                    CODIGO = table.Column<string>(type: "NVARCHAR2(60)", maxLength: 60, nullable: false),
                    NOMBRE = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: false),
                    INICIO = table.Column<DateTime>(type: "DATE", nullable: true),
                    FIN = table.Column<DateTime>(type: "DATE", nullable: true),
                    VIGENTE = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    PUBLICADO_POR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CAMPANA", x => x.CODIGO);
                    table.CheckConstraint("CK_CAMPANA_FECHAS", "FIN IS NULL OR INICIO IS NULL OR FIN >= INICIO");
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS01",
                columns: table => new
                {
                    EventoId = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Consumidor = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    ProcesadoEn = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX", x => new { x.EventoId, x.Consumidor });
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX",
                schema: "MS01",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Tipo = table.Column<string>(type: "NVARCHAR2(300)", maxLength: 300, nullable: false),
                    ClaveEnrutamiento = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Contenido = table.Column<string>(type: "NCLOB", nullable: false),
                    Traceparent = table.Column<string>(type: "NVARCHAR2(55)", maxLength: 55, nullable: true),
                    OcurridoEn = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    PublicadoEn = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Intentos = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    UltimoError = table.Column<string>(type: "NVARCHAR2(2000)", maxLength: 2000, nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS01",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CAMPANA", schema: "MS01");

            migrationBuilder.DropTable(name: "INBOX", schema: "MS01");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS01");
        }
    }
}
