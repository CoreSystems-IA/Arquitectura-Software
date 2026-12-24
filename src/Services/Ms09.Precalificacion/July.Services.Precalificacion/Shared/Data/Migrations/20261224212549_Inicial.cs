using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Precalificaciones.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS09");

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS09",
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
                schema: "MS09",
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
                schema: "MS09",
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
                    table.CheckConstraint("CK_REGLA_TIPO", "TIPO = ''PRECALIFICACION''");
                }
            );

            migrationBuilder.CreateTable(
                name: "REGLA_PARAMETRO",
                schema: "MS09",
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
                        principalSchema: "MS09",
                        principalTable: "REGLA_NEGOCIO",
                        principalColumn: "ID_REGLA",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS09",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );

            migrationBuilder.CreateIndex(
                name: "UQ_REGLA_VERSION",
                schema: "MS09",
                table: "REGLA_NEGOCIO",
                columns: new[] { "TIPO", "VERSION" },
                unique: true
            );

            // DAT-02 ux_regla_vigente: una sola regla vigente por tipo.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX MS09.UX_REGLA_VIGENTE ON MS09.REGLA_NEGOCIO (CASE WHEN VIGENTE = 1 THEN TIPO END)"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "INBOX", schema: "MS09");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS09");

            migrationBuilder.DropTable(name: "REGLA_PARAMETRO", schema: "MS09");

            migrationBuilder.DropTable(name: "REGLA_NEGOCIO", schema: "MS09");
        }
    }
}
