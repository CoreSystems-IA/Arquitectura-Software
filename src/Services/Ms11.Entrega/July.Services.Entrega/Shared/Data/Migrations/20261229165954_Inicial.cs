using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Entrega.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS11");

            migrationBuilder.CreateTable(
                name: "FICHA_LEAD",
                schema: "MS11",
                columns: table => new
                {
                    ID_LEAD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REVISION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ENTREGAR = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    PROXIMO_INTENTO = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    INTENTOS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GENERADA_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    ID_PROSPECTO = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_CONVERSACION = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LINEA_CODIGO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    NUMERO_SEGUIMIENTO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    NECESIDAD = table.Column<string>(type: "NCLOB", nullable: true),
                    RESULTADO = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true
                    ),
                    PRECALIFICADO_EN = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    ID_SOLICITUD = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ID_SIMULACION = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CAPACIDAD_PAGO = table.Column<decimal>(
                        type: "DECIMAL(14,2)",
                        precision: 14,
                        scale: 2,
                        nullable: true
                    ),
                    RESULTADO_CONDICIONADO = table.Column<bool>(type: "BOOLEAN", nullable: true),
                    FACTORES = table.Column<string>(type: "NCLOB", nullable: true),
                    NUMERO_CASO_REVISION = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: true),
                    VERSION_REGLAS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    NOMBRES_CIFRADO = table.Column<byte[]>(type: "BLOB", nullable: true),
                    CEDULA_CIFRADA = table.Column<byte[]>(type: "BLOB", nullable: true),
                    TELEFONO_CIFRADO = table.Column<byte[]>(type: "BLOB", nullable: true),
                    CORREO_CIFRADO = table.Column<byte[]>(type: "BLOB", nullable: true),
                    CONDICION_SOCIO = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true
                    ),
                    EDAD = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    ACTIVIDAD_REGISTRADA = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    MONTO = table.Column<decimal>(type: "DECIMAL(14,2)", precision: 14, scale: 2, nullable: true),
                    PLAZO = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    DESTINO = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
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
                    ACTIVIDAD_ECONOMICA = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    ACTIVIDAD_ORIGEN = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true
                    ),
                    VERSION_LINEA = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    TASA = table.Column<decimal>(type: "DECIMAL(7,4)", precision: 7, scale: 4, nullable: true),
                    CUOTA_MENSUAL = table.Column<decimal>(
                        type: "DECIMAL(14,2)",
                        precision: 14,
                        scale: 2,
                        nullable: true
                    ),
                    TOTAL_PAGAR = table.Column<decimal>(type: "DECIMAL(14,2)", precision: 14, scale: 2, nullable: true),
                    ID_CITA = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    AGENCIA_CODIGO = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: true),
                    FECHA_CITA = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    CITA_REGISTRADA_EN = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    PRIORIDAD = table.Column<string>(
                        type: "VARCHAR2(10)",
                        unicode: false,
                        maxLength: 10,
                        nullable: true
                    ),
                    ID_REGLA_PRIORIDAD = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ID_ASESOR = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FECHA_ASIGNACION = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FICHA_LEAD", x => x.ID_LEAD);
                    table.CheckConstraint(
                        "CK_FICHA_PRIORIDAD",
                        "(PRIORIDAD IS NULL AND ID_REGLA_PRIORIDAD IS NULL) OR (PRIORIDAD IS NOT NULL AND ID_REGLA_PRIORIDAD IS NOT NULL)"
                    );
                    table.CheckConstraint(
                        "CK_FICHA_PRIORIDAD_VALOR",
                        "PRIORIDAD IN (''CALIENTE'', ''TIBIO'', ''FRIO'')"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS11",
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
                schema: "MS11",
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
                name: "REGLA_NEGOCIO",
                schema: "MS11",
                columns: table => new
                {
                    ID_REGLA = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TIPO = table.Column<string>(type: "VARCHAR2(20)", unicode: false, maxLength: 20, nullable: false),
                    PUBLICADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    VERSION = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    VIGENTE = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    PUBLICADO_POR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_REGLA_NEGOCIO", x => x.ID_REGLA);
                    table.CheckConstraint("CK_REGLA_TIPO", "TIPO = ''PRIORIDAD''");
                }
            );

            migrationBuilder.CreateTable(
                name: "REGLA_PARAMETRO",
                schema: "MS11",
                columns: table => new
                {
                    CLAVE = table.Column<string>(type: "NVARCHAR2(60)", maxLength: 60, nullable: false),
                    ID_REGLA = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALOR = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_REGLA_PARAMETRO", x => new { x.ID_REGLA, x.CLAVE });
                    table.ForeignKey(
                        name: "FK_REGLA_PARAMETRO_REGLA_NEGOCIO_ID_REGLA",
                        column: x => x.ID_REGLA,
                        principalSchema: "MS11",
                        principalTable: "REGLA_NEGOCIO",
                        principalColumn: "ID_REGLA",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_FICHA_PENDIENTE",
                schema: "MS11",
                table: "FICHA_LEAD",
                column: "PROXIMO_INTENTO"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS11",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );

            migrationBuilder.CreateIndex(
                name: "UQ_REGLA_VERSION",
                schema: "MS11",
                table: "REGLA_NEGOCIO",
                columns: new[] { "TIPO", "VERSION" },
                unique: true
            );

            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX MS11.UX_REGLA_VIGENTE ON MS11.REGLA_NEGOCIO (CASE WHEN VIGENTE = 1 THEN TIPO END)"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "FICHA_LEAD", schema: "MS11");

            migrationBuilder.DropTable(name: "INBOX", schema: "MS11");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS11");

            migrationBuilder.DropTable(name: "REGLA_PARAMETRO", schema: "MS11");

            migrationBuilder.DropTable(name: "REGLA_NEGOCIO", schema: "MS11");
        }
    }
}
