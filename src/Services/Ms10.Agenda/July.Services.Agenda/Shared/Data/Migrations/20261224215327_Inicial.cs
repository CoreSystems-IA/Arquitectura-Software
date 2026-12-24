using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Agenda.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS10");

            migrationBuilder.CreateTable(
                name: "AGENCIA",
                schema: "MS10",
                columns: table => new
                {
                    CODIGO = table.Column<string>(type: "VARCHAR2(10)", unicode: false, maxLength: 10, nullable: false),
                    NOMBRE = table.Column<string>(type: "NVARCHAR2(120)", maxLength: 120, nullable: false),
                    ACTIVA = table.Column<bool>(type: "BOOLEAN", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AGENCIA", x => x.CODIGO);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS10",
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
                schema: "MS10",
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
                name: "HORARIO_AGENCIA",
                schema: "MS10",
                columns: table => new
                {
                    AGENCIA = table.Column<string>(
                        type: "VARCHAR2(10)",
                        unicode: false,
                        maxLength: 10,
                        nullable: false
                    ),
                    FECHA_HORA = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    PUBLICADO_POR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PUBLICADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HORARIO_AGENCIA", x => new { x.AGENCIA, x.FECHA_HORA });
                    table.ForeignKey(
                        name: "FK_HORARIO_AGENCIA_AGENCIA_AGENCIA",
                        column: x => x.AGENCIA,
                        principalSchema: "MS10",
                        principalTable: "AGENCIA",
                        principalColumn: "CODIGO",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CITA",
                schema: "MS10",
                columns: table => new
                {
                    ID_CITA = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_LEAD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AGENCIA_CODIGO = table.Column<string>(
                        type: "VARCHAR2(10)",
                        unicode: false,
                        maxLength: 10,
                        nullable: false
                    ),
                    FECHA_HORA = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    ESTADO = table.Column<string>(type: "VARCHAR2(20)", unicode: false, maxLength: 20, nullable: false),
                    RESERVADA_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CITA", x => x.ID_CITA);
                    table.CheckConstraint(
                        "CK_CITA_ESTADO",
                        "ESTADO IN (''RESERVADA'', ''CONFIRMADA'', ''REPROGRAMADA'', ''ATENDIDA'')"
                    );
                    table.ForeignKey(
                        name: "FK_CITA_HORARIO_AGENCIA_AGENCIA_CODIGO_FECHA_HORA",
                        columns: x => new { x.AGENCIA_CODIGO, x.FECHA_HORA },
                        principalSchema: "MS10",
                        principalTable: "HORARIO_AGENCIA",
                        principalColumns: new[] { "AGENCIA", "FECHA_HORA" },
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(name: "IX_CITA_LEAD", schema: "MS10", table: "CITA", column: "ID_LEAD");

            migrationBuilder.CreateIndex(
                name: "UQ_CITA_HORARIO",
                schema: "MS10",
                table: "CITA",
                columns: new[] { "AGENCIA_CODIGO", "FECHA_HORA" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS10",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CITA", schema: "MS10");

            migrationBuilder.DropTable(name: "INBOX", schema: "MS10");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS10");

            migrationBuilder.DropTable(name: "HORARIO_AGENCIA", schema: "MS10");

            migrationBuilder.DropTable(name: "AGENCIA", schema: "MS10");
        }
    }
}
