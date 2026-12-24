using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Conversaciones.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS02");

            migrationBuilder.CreateTable(
                name: "CONVERSACION",
                schema: "MS02",
                columns: table => new
                {
                    ID_CONVERSACION = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_PROSPECTO = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CANAL = table.Column<string>(type: "VARCHAR2(10)", unicode: false, maxLength: 10, nullable: false),
                    CAMPANA_ETIQUETA = table.Column<string>(type: "NVARCHAR2(120)", maxLength: 120, nullable: true),
                    CAMPANA_CODIGO = table.Column<string>(type: "NVARCHAR2(60)", maxLength: 60, nullable: true),
                    TOKEN_SESION_HASH = table.Column<byte[]>(type: "RAW(32)", maxLength: 32, nullable: true),
                    ESTADO = table.Column<string>(type: "VARCHAR2(12)", unicode: false, maxLength: 12, nullable: false),
                    ULTIMO_PASO = table.Column<string>(type: "NVARCHAR2(12)", maxLength: 12, nullable: false),
                    FECHA_ULTIMA_ACTIVIDAD = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: false
                    ),
                    ID_ASESOR_ASIGNADO = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ABIERTA_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    LINEA_PROPUESTA = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    NECESIDAD = table.Column<string>(type: "NCLOB", nullable: true),
                    NUMERO_SEGUIMIENTO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    VERSION_AVISO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CONVERSACION", x => x.ID_CONVERSACION);
                    table.CheckConstraint(
                        "CK_CONVERSACION_CAMPANA",
                        "CAMPANA_CODIGO IS NULL OR CAMPANA_ETIQUETA IS NOT NULL"
                    );
                    table.CheckConstraint("CK_CONVERSACION_CANAL", "CANAL IN (''WHATSAPP'', ''WEB'')");
                    table.CheckConstraint(
                        "CK_CONVERSACION_DERIVADA",
                        "ESTADO <> ''DERIVADA'' OR ID_ASESOR_ASIGNADO IS NOT NULL"
                    );
                    table.CheckConstraint(
                        "CK_CONVERSACION_ESTADO",
                        "ESTADO IN (''ACTIVA'', ''EN_COLA'', ''DERIVADA'', ''ABANDONADA'', ''CERRADA'')"
                    );
                    table.CheckConstraint("CK_CONVERSACION_TOKEN", "CANAL = ''WEB'' OR TOKEN_SESION_HASH IS NULL");
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS02",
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
                schema: "MS02",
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
                name: "PLANTILLA_MENSAJE",
                schema: "MS02",
                columns: table => new
                {
                    ID_PLANTILLA = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TIPO = table.Column<string>(type: "VARCHAR2(20)", unicode: false, maxLength: 20, nullable: false),
                    CLAVE = table.Column<string>(type: "NVARCHAR2(120)", maxLength: 120, nullable: true),
                    VERSION = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    VIGENTE = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    PUBLICADO_POR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PUBLICADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    TEXTO = table.Column<string>(type: "NCLOB", nullable: false),
                    PLANTILLA_PROVEEDOR = table.Column<string>(type: "NVARCHAR2(120)", maxLength: 120, nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLANTILLA_MENSAJE", x => x.ID_PLANTILLA);
                    table.CheckConstraint(
                        "CK_PLANTILLA_PROVEEDOR",
                        "TIPO NOT IN (''RETOMA'', ''RECORDATORIO'', ''REACTIVACION'') OR PLANTILLA_PROVEEDOR IS NOT NULL"
                    );
                    table.CheckConstraint(
                        "CK_PLANTILLA_TIPO",
                        "TIPO IN (''BIENVENIDA'', ''AVISO_PRIVACIDAD'', ''MENU'', ''MENU_BASICO'', ''PREGUNTA_FRECUENTE'', ''RETOMA'', ''RECORDATORIO'', ''REACTIVACION'')"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "MENSAJE",
                schema: "MS02",
                columns: table => new
                {
                    ID_MENSAJE = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_CONVERSACION = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_EXTERNO = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: true),
                    EMISOR = table.Column<string>(type: "VARCHAR2(12)", unicode: false, maxLength: 12, nullable: false),
                    ID_COLABORADOR_EMISOR = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ID_COLABORADOR_DESTINO = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TIPO = table.Column<string>(type: "VARCHAR2(10)", unicode: false, maxLength: 10, nullable: false),
                    CONTENIDO = table.Column<string>(type: "NCLOB", nullable: true),
                    FECHA_HORA = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MENSAJE", x => x.ID_MENSAJE);
                    table.CheckConstraint(
                        "CK_MENSAJE_EMISOR",
                        "(EMISOR IN (''ASESOR'', ''COLABORADOR'') AND ID_COLABORADOR_EMISOR IS NOT NULL) OR (EMISOR NOT IN (''ASESOR'', ''COLABORADOR'') AND ID_COLABORADOR_EMISOR IS NULL)"
                    );
                    table.CheckConstraint(
                        "CK_MENSAJE_EMISOR_VALOR",
                        "EMISOR IN (''PROSPECTO'', ''JULY'', ''ASESOR'', ''COLABORADOR'')"
                    );
                    table.CheckConstraint(
                        "CK_MENSAJE_TIPO",
                        "TIPO IN (''TEXTO'', ''AUDIO'', ''IMAGEN'', ''PLANTILLA'', ''AVISO'')"
                    );
                    table.ForeignKey(
                        name: "FK_MENSAJE_CONVERSACION_ID_CONVERSACION",
                        column: x => x.ID_CONVERSACION,
                        principalSchema: "MS02",
                        principalTable: "CONVERSACION",
                        principalColumn: "ID_CONVERSACION",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PLANTILLA_OPCION",
                schema: "MS02",
                columns: table => new
                {
                    ORDEN = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ID_PLANTILLA = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TEXTO = table.Column<string>(type: "NVARCHAR2(120)", maxLength: 120, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLANTILLA_OPCION", x => new { x.ID_PLANTILLA, x.ORDEN });
                    table.CheckConstraint("CK_PLANTILLA_OPCION_ORDEN", "ORDEN > 0");
                    table.ForeignKey(
                        name: "FK_PLANTILLA_OPCION_PLANTILLA_MENSAJE_ID_PLANTILLA",
                        column: x => x.ID_PLANTILLA,
                        principalSchema: "MS02",
                        principalTable: "PLANTILLA_MENSAJE",
                        principalColumn: "ID_PLANTILLA",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "MENSAJE_ADJUNTO",
                schema: "MS02",
                columns: table => new
                {
                    ORDEN = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ID_MENSAJE = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    URL = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MENSAJE_ADJUNTO", x => new { x.ID_MENSAJE, x.ORDEN });
                    table.CheckConstraint("CK_MENSAJE_ADJUNTO_ORDEN", "ORDEN > 0");
                    table.ForeignKey(
                        name: "FK_MENSAJE_ADJUNTO_MENSAJE_ID_MENSAJE",
                        column: x => x.ID_MENSAJE,
                        principalSchema: "MS02",
                        principalTable: "MENSAJE",
                        principalColumn: "ID_MENSAJE",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "MENSAJE_OPCION",
                schema: "MS02",
                columns: table => new
                {
                    ORDEN = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ID_MENSAJE = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TEXTO = table.Column<string>(type: "NVARCHAR2(120)", maxLength: 120, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MENSAJE_OPCION", x => new { x.ID_MENSAJE, x.ORDEN });
                    table.CheckConstraint("CK_MENSAJE_OPCION_ORDEN", "ORDEN > 0");
                    table.ForeignKey(
                        name: "FK_MENSAJE_OPCION_MENSAJE_ID_MENSAJE",
                        column: x => x.ID_MENSAJE,
                        principalSchema: "MS02",
                        principalTable: "MENSAJE",
                        principalColumn: "ID_MENSAJE",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONVERSACION_PROSPECTO",
                schema: "MS02",
                table: "CONVERSACION",
                column: "ID_PROSPECTO"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MENSAJE_HISTORIAL",
                schema: "MS02",
                table: "MENSAJE",
                columns: new[] { "ID_CONVERSACION", "FECHA_HORA" }
            );

            migrationBuilder.CreateIndex(
                name: "UX_MENSAJE_ID_EXTERNO",
                schema: "MS02",
                table: "MENSAJE",
                column: "ID_EXTERNO",
                unique: true,
                filter: "\"ID_EXTERNO\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS02",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );

            migrationBuilder.CreateIndex(
                name: "UQ_PLANTILLA_VERSION",
                schema: "MS02",
                table: "PLANTILLA_MENSAJE",
                columns: new[] { "TIPO", "CLAVE", "VERSION" },
                unique: true,
                filter: "\"CLAVE\" IS NOT NULL"
            );

            // Índices parciales de DAT-02 (y «una conversación abierta»): en Oracle, índices por función.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX MS02.UX_CONVERSACION_ABIERTA ON MS02.CONVERSACION "
                    + "(CASE WHEN ESTADO <> 'CERRADA' THEN ID_PROSPECTO END, "
                    + "CASE WHEN ESTADO <> 'CERRADA' THEN CANAL END)"
            );
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX MS02.UX_PLANTILLA_VIGENTE ON MS02.PLANTILLA_MENSAJE "
                    + "(CASE WHEN VIGENTE = 1 THEN TIPO END, CASE WHEN VIGENTE = 1 THEN CLAVE END)"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "INBOX", schema: "MS02");

            migrationBuilder.DropTable(name: "MENSAJE_ADJUNTO", schema: "MS02");

            migrationBuilder.DropTable(name: "MENSAJE_OPCION", schema: "MS02");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS02");

            migrationBuilder.DropTable(name: "PLANTILLA_OPCION", schema: "MS02");

            migrationBuilder.DropTable(name: "MENSAJE", schema: "MS02");

            migrationBuilder.DropTable(name: "PLANTILLA_MENSAJE", schema: "MS02");

            migrationBuilder.DropTable(name: "CONVERSACION", schema: "MS02");
        }
    }
}
