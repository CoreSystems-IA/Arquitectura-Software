using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Solicitudes.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS06");

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS06",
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
                schema: "MS06",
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
                name: "SOLICITUD_CREDITO",
                schema: "MS06",
                columns: table => new
                {
                    ID_SOLICITUD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_LEAD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_PROSPECTO = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LINEA_CODIGO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    MONTO = table.Column<decimal>(type: "DECIMAL(14,2)", precision: 14, scale: 2, nullable: true),
                    PLAZO = table.Column<short>(type: "NUMBER(5)", nullable: true),
                    DESTINO = table.Column<string>(type: "NVARCHAR2(300)", maxLength: 300, nullable: true),
                    INGRESOS_MENSUALES = table.Column<decimal>(
                        type: "DECIMAL(14,2)",
                        precision: 14,
                        scale: 2,
                        nullable: true
                    ),
                    INGRESOS_ORIGEN = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true
                    ),
                    ACTIVIDAD_ECONOMICA = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: true),
                    ACTIVIDAD_ORIGEN = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true
                    ),
                    ESTADO = table.Column<string>(type: "VARCHAR2(20)", unicode: false, maxLength: 20, nullable: false),
                    CREADA_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SOLICITUD_CREDITO", x => x.ID_SOLICITUD);
                    table.CheckConstraint(
                        "CK_SOLICITUD_ACTIVIDAD",
                        "(ACTIVIDAD_ECONOMICA IS NULL AND ACTIVIDAD_ORIGEN IS NULL) OR (ACTIVIDAD_ECONOMICA IS NOT NULL AND ACTIVIDAD_ORIGEN IS NOT NULL)"
                    );
                    table.CheckConstraint(
                        "CK_SOLICITUD_COMPLETA",
                        "ESTADO = ''EN_CAPTURA'' OR (MONTO IS NOT NULL AND PLAZO IS NOT NULL AND DESTINO IS NOT NULL AND INGRESOS_MENSUALES IS NOT NULL AND ACTIVIDAD_ECONOMICA IS NOT NULL)"
                    );
                    table.CheckConstraint(
                        "CK_SOLICITUD_ESTADO",
                        "ESTADO IN (''EN_CAPTURA'', ''CONFIRMADA'', ''EN_RESOLUCION'', ''APROBADA'', ''NEGADA'')"
                    );
                    table.CheckConstraint(
                        "CK_SOLICITUD_INGRESOS",
                        "(INGRESOS_MENSUALES IS NULL AND INGRESOS_ORIGEN IS NULL) OR (INGRESOS_MENSUALES IS NOT NULL AND INGRESOS_ORIGEN IS NOT NULL)"
                    );
                    table.CheckConstraint("CK_SOLICITUD_INGRESOS_VALOR", "INGRESOS_MENSUALES >= 0");
                    table.CheckConstraint("CK_SOLICITUD_MONTO", "MONTO > 0");
                    table.CheckConstraint("CK_SOLICITUD_PLAZO", "PLAZO > 0");
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS06",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );

            migrationBuilder.CreateIndex(
                name: "UQ_SOLICITUD_LEAD",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                column: "ID_LEAD",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "INBOX", schema: "MS06");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS06");

            migrationBuilder.DropTable(name: "SOLICITUD_CREDITO", schema: "MS06");
        }
    }
}
