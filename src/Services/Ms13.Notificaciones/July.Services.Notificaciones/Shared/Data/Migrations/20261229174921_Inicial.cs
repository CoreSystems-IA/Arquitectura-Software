using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Notificaciones.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS13");

            migrationBuilder.CreateTable(
                name: "AVISO",
                schema: "MS13",
                columns: table => new
                {
                    ID_AVISO = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROL_DESTINO = table.Column<string>(
                        type: "VARCHAR2(30)",
                        unicode: false,
                        maxLength: 30,
                        nullable: true
                    ),
                    ID_COLABORADOR = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    AGENCIA = table.Column<string>(type: "VARCHAR2(10)", unicode: false, maxLength: 10, nullable: true),
                    CONTENIDO = table.Column<string>(type: "NVARCHAR2(2000)", maxLength: 2000, nullable: false),
                    ESTADO = table.Column<string>(type: "VARCHAR2(20)", unicode: false, maxLength: 20, nullable: false),
                    INTENTOS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PROXIMO_INTENTO = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    CREADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    VERSION_FILA = table.Column<int>(type: "NUMBER(10)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AVISO", x => x.ID_AVISO);
                    table.CheckConstraint(
                        "CK_AVISO_DESTINO",
                        "(ROL_DESTINO IS NULL AND ID_COLABORADOR IS NOT NULL) OR (ROL_DESTINO IS NOT NULL AND ID_COLABORADOR IS NULL)"
                    );
                    table.CheckConstraint("CK_AVISO_ESTADO", "ESTADO IN (''PENDIENTE'', ''ENVIADO'', ''FALLIDO'')");
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS13",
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
                schema: "MS13",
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
                name: "AVISO_ENVIO",
                schema: "MS13",
                columns: table => new
                {
                    ID_AVISO = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INTENTO = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FECHA = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    RESULTADO = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: false
                    ),
                    MOTIVO = table.Column<string>(type: "VARCHAR2(40)", unicode: false, maxLength: 40, nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AVISO_ENVIO", x => new { x.ID_AVISO, x.INTENTO });
                    table.ForeignKey(
                        name: "FK_AVISO_ENVIO_AVISO_ID_AVISO",
                        column: x => x.ID_AVISO,
                        principalSchema: "MS13",
                        principalTable: "AVISO",
                        principalColumn: "ID_AVISO",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AVISO_LECTURA",
                schema: "MS13",
                columns: table => new
                {
                    ID_AVISO = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_COLABORADOR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEIDO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AVISO_LECTURA", x => new { x.ID_AVISO, x.ID_COLABORADOR });
                    table.ForeignKey(
                        name: "FK_AVISO_LECTURA_AVISO_ID_AVISO",
                        column: x => x.ID_AVISO,
                        principalSchema: "MS13",
                        principalTable: "AVISO",
                        principalColumn: "ID_AVISO",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(name: "IX_AVISO_CREADO", schema: "MS13", table: "AVISO", column: "CREADO_EN");

            migrationBuilder.CreateIndex(
                name: "IX_AVISO_PENDIENTE",
                schema: "MS13",
                table: "AVISO",
                columns: new[] { "ESTADO", "PROXIMO_INTENTO" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS13",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AVISO_ENVIO", schema: "MS13");

            migrationBuilder.DropTable(name: "AVISO_LECTURA", schema: "MS13");

            migrationBuilder.DropTable(name: "INBOX", schema: "MS13");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS13");

            migrationBuilder.DropTable(name: "AVISO", schema: "MS13");
        }
    }
}
