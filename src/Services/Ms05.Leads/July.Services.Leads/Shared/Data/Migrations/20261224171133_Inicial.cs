using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Leads.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS05");

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS05",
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
                name: "LEAD",
                schema: "MS05",
                columns: table => new
                {
                    ID_LEAD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NUMERO_SEGUIMIENTO = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: false
                    ),
                    ID_PROSPECTO = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_CONVERSACION = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LINEA_CODIGO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NECESIDAD = table.Column<string>(type: "NCLOB", nullable: false),
                    ESTADO = table.Column<string>(type: "VARCHAR2(20)", unicode: false, maxLength: 20, nullable: false),
                    FECHA_REGISTRO = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LEAD", x => x.ID_LEAD);
                    table.CheckConstraint(
                        "CK_LEAD_ESTADO",
                        "ESTADO IN (''NUEVO'', ''EN_CAPTURA'', ''PRECALIFICADO'', ''ASIGNADO'', ''EN_GESTION'', ''DESEMBOLSADO'', ''PERDIDO'')"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX",
                schema: "MS05",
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

            migrationBuilder.CreateIndex(name: "IX_LEAD_ESTADO", schema: "MS05", table: "LEAD", column: "ESTADO");

            migrationBuilder.CreateIndex(
                name: "IX_LEAD_PROSPECTO",
                schema: "MS05",
                table: "LEAD",
                column: "ID_PROSPECTO"
            );

            migrationBuilder.CreateIndex(
                name: "UQ_LEAD_CONVERSACION",
                schema: "MS05",
                table: "LEAD",
                column: "ID_CONVERSACION",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "UQ_LEAD_NUMERO",
                schema: "MS05",
                table: "LEAD",
                column: "NUMERO_SEGUIMIENTO",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS05",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "INBOX", schema: "MS05");

            migrationBuilder.DropTable(name: "LEAD", schema: "MS05");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS05");
        }
    }
}
