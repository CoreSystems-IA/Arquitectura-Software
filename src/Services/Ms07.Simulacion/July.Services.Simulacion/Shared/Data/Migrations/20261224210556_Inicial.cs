using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Simulaciones.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS07");

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS07",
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
                schema: "MS07",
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

            migrationBuilder.CreateTable(
                name: "SIMULACION",
                schema: "MS07",
                columns: table => new
                {
                    ID_SIMULACION = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_SOLICITUD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_LINEA_VERSION = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LINEA_CODIGO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    LINEA_VERSION = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ORIGEN = table.Column<string>(type: "VARCHAR2(20)", unicode: false, maxLength: 20, nullable: false),
                    MONTO = table.Column<decimal>(type: "DECIMAL(14,2)", precision: 14, scale: 2, nullable: false),
                    PLAZO = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    TASA = table.Column<decimal>(type: "DECIMAL(7,4)", precision: 7, scale: 4, nullable: false),
                    CUOTA_MENSUAL = table.Column<decimal>(
                        type: "DECIMAL(14,2)",
                        precision: 14,
                        scale: 2,
                        nullable: false
                    ),
                    INTERESES = table.Column<decimal>(type: "DECIMAL(14,2)", precision: 14, scale: 2, nullable: false),
                    SEGUROS = table.Column<decimal>(type: "DECIMAL(14,2)", precision: 14, scale: 2, nullable: false),
                    CARGOS = table.Column<decimal>(type: "DECIMAL(14,2)", precision: 14, scale: 2, nullable: false),
                    TOTAL_PAGAR = table.Column<decimal>(
                        type: "DECIMAL(14,2)",
                        precision: 14,
                        scale: 2,
                        nullable: false
                    ),
                    CALCULADA_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SIMULACION", x => x.ID_SIMULACION);
                    table.CheckConstraint("CK_SIMULACION_CARGOS", "CARGOS >= 0");
                    table.CheckConstraint("CK_SIMULACION_CUOTA", "CUOTA_MENSUAL > 0");
                    table.CheckConstraint("CK_SIMULACION_INTERESES", "INTERESES >= 0");
                    table.CheckConstraint("CK_SIMULACION_MONTO", "MONTO > 0");
                    table.CheckConstraint(
                        "CK_SIMULACION_ORIGEN",
                        "ORIGEN IN (''SOLICITADA'', ''COMPARADA'', ''SUGERIDA'')"
                    );
                    table.CheckConstraint("CK_SIMULACION_PLAZO", "PLAZO > 0");
                    table.CheckConstraint("CK_SIMULACION_SEGUROS", "SEGUROS >= 0");
                    table.CheckConstraint("CK_SIMULACION_TASA", "TASA >= 0 AND TASA < 1");
                    table.CheckConstraint("CK_SIMULACION_TOTAL", "TOTAL_PAGAR = MONTO + INTERESES + SEGUROS + CARGOS");
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS07",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIMULACION_SOLICITUD",
                schema: "MS07",
                table: "SIMULACION",
                column: "ID_SOLICITUD"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "INBOX", schema: "MS07");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS07");

            migrationBuilder.DropTable(name: "SIMULACION", schema: "MS07");
        }
    }
}
