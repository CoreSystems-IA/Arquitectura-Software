using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Asignacion.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS12");

            migrationBuilder.CreateTable(
                name: "ASIGNACION",
                schema: "MS12",
                columns: table => new
                {
                    ID_LEAD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_CONVERSACION = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ID_PROSPECTO = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LINEA_CODIGO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    AGENCIA_CODIGO = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: true),
                    CITA_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    ESTADO = table.Column<string>(type: "VARCHAR2(12)", unicode: false, maxLength: 12, nullable: false),
                    ID_ASESOR = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ID_ASESOR_ANTERIOR = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ID_REGLA = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FECHA_ASIGNACION = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    VENCE_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    CREADA_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    PROXIMO_INTENTO_EN = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ASIGNACION", x => x.ID_LEAD);
                    table.CheckConstraint(
                        "CK_ASIGNACION_ASESOR",
                        "ESTADO NOT IN (''ASIGNADO'', ''EN_GESTION'') OR (ID_ASESOR IS NOT NULL AND ID_REGLA IS NOT NULL AND FECHA_ASIGNACION IS NOT NULL AND VENCE_EN IS NOT NULL)"
                    );
                    table.CheckConstraint(
                        "CK_ASIGNACION_ESTADO",
                        "ESTADO IN (''EN_ESPERA'', ''SIN_ASESOR'', ''ASIGNADO'', ''EN_GESTION'', ''CERRADO'')"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "COLABORADOR",
                schema: "MS12",
                columns: table => new
                {
                    ID_COLABORADOR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NOMBRE = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: false),
                    ROL = table.Column<string>(type: "VARCHAR2(20)", unicode: false, maxLength: 20, nullable: false),
                    AGENCIA_CODIGO = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: true),
                    CORREO_CIFRADO = table.Column<byte[]>(type: "BLOB", nullable: false),
                    CORREO_INDICE = table.Column<byte[]>(type: "RAW(32)", maxLength: 32, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COLABORADOR", x => x.ID_COLABORADOR);
                    table.CheckConstraint(
                        "CK_COLABORADOR_AGENCIA",
                        "ROL NOT IN (''ASESOR'', ''AGENCIA'') OR AGENCIA_CODIGO IS NOT NULL"
                    );
                    table.CheckConstraint(
                        "CK_COLABORADOR_ROL",
                        "ROL IN (''MARKETING'', ''ADMINISTRADOR'', ''PRODUCTOS_CREDITO'', ''COMITE_CREDITO'', ''JEFE_COMERCIAL'', ''AGENCIA'', ''PROTECCION_DATOS'', ''ASESOR'')"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS12",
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
                schema: "MS12",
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
                schema: "MS12",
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
                    table.CheckConstraint("CK_REGLA_TIPO", "TIPO = ''ENRUTAMIENTO''");
                }
            );

            migrationBuilder.CreateTable(
                name: "ASESOR_COMERCIAL",
                schema: "MS12",
                columns: table => new
                {
                    ID_COLABORADOR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DISPONIBLE = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ASESOR_COMERCIAL", x => x.ID_COLABORADOR);
                    table.ForeignKey(
                        name: "FK_ASESOR_COMERCIAL_COLABORADOR_ID_COLABORADOR",
                        column: x => x.ID_COLABORADOR,
                        principalSchema: "MS12",
                        principalTable: "COLABORADOR",
                        principalColumn: "ID_COLABORADOR",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "REGLA_PARAMETRO",
                schema: "MS12",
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
                        principalSchema: "MS12",
                        principalTable: "REGLA_NEGOCIO",
                        principalColumn: "ID_REGLA",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ASESOR_LINEA",
                schema: "MS12",
                columns: table => new
                {
                    LINEA_CODIGO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ID_ASESOR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ASESOR_LINEA", x => new { x.ID_ASESOR, x.LINEA_CODIGO });
                    table.ForeignKey(
                        name: "FK_ASESOR_LINEA_ASESOR_COMERCIAL_ID_ASESOR",
                        column: x => x.ID_ASESOR,
                        principalSchema: "MS12",
                        principalTable: "ASESOR_COMERCIAL",
                        principalColumn: "ID_COLABORADOR",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ASIGNACION_ASESOR",
                schema: "MS12",
                table: "ASIGNACION",
                columns: new[] { "ID_ASESOR", "ESTADO" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ASIGNACION_PROXIMO",
                schema: "MS12",
                table: "ASIGNACION",
                column: "PROXIMO_INTENTO_EN"
            );

            migrationBuilder.CreateIndex(
                name: "UQ_COLABORADOR_CORREO",
                schema: "MS12",
                table: "COLABORADOR",
                column: "CORREO_INDICE",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS12",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );

            migrationBuilder.CreateIndex(
                name: "UQ_REGLA_VERSION",
                schema: "MS12",
                table: "REGLA_NEGOCIO",
                columns: new[] { "TIPO", "VERSION" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ASESOR_LINEA", schema: "MS12");

            migrationBuilder.DropTable(name: "ASIGNACION", schema: "MS12");

            migrationBuilder.DropTable(name: "INBOX", schema: "MS12");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS12");

            migrationBuilder.DropTable(name: "REGLA_PARAMETRO", schema: "MS12");

            migrationBuilder.DropTable(name: "ASESOR_COMERCIAL", schema: "MS12");

            migrationBuilder.DropTable(name: "REGLA_NEGOCIO", schema: "MS12");

            migrationBuilder.DropTable(name: "COLABORADOR", schema: "MS12");
        }
    }
}
