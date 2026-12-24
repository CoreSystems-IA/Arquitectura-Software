using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Catalogo.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS08");

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS08",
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
                name: "LINEA_CREDITO",
                schema: "MS08",
                columns: table => new
                {
                    CODIGO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LINEA_CREDITO", x => x.CODIGO);
                }
            );

            migrationBuilder.CreateTable(
                name: "LINEA_TASA",
                schema: "MS08",
                columns: table => new
                {
                    LINEA_CLAVE = table.Column<string>(type: "NVARCHAR2(60)", maxLength: 60, nullable: false),
                    TASA = table.Column<decimal>(type: "DECIMAL(7,4)", precision: 7, scale: 4, nullable: false),
                    APROBADO_POR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OCURRIDO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    REVISION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LINEA_TASA", x => x.LINEA_CLAVE);
                    table.CheckConstraint("CK_TASA_APROBADA", "TASA >= 0 AND TASA < 1");
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX",
                schema: "MS08",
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
                name: "LINEA_CREDITO_VERSION",
                schema: "MS08",
                columns: table => new
                {
                    ID_LINEA_VERSION = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LINEA_CODIGO = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NOMBRE = table.Column<string>(type: "NVARCHAR2(120)", maxLength: 120, nullable: false),
                    TASA = table.Column<decimal>(type: "DECIMAL(7,4)", precision: 7, scale: 4, nullable: false),
                    MONTO_MINIMO = table.Column<decimal>(
                        type: "DECIMAL(14,2)",
                        precision: 14,
                        scale: 2,
                        nullable: false
                    ),
                    MONTO_MAXIMO = table.Column<decimal>(
                        type: "DECIMAL(14,2)",
                        precision: 14,
                        scale: 2,
                        nullable: false
                    ),
                    SEGURO_TASA_MENSUAL = table.Column<decimal>(
                        type: "DECIMAL(7,4)",
                        precision: 7,
                        scale: 4,
                        nullable: false
                    ),
                    CARGOS_FIJOS = table.Column<decimal>(
                        type: "DECIMAL(14,2)",
                        precision: 14,
                        scale: 2,
                        nullable: false
                    ),
                    PUBLICADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    VERSION = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    VIGENTE = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    PUBLICADO_POR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LINEA_CREDITO_VERSION", x => x.ID_LINEA_VERSION);
                    table.CheckConstraint("CK_LINEA_CARGOS", "CARGOS_FIJOS >= 0");
                    table.CheckConstraint("CK_LINEA_MONTO_MINIMO", "MONTO_MINIMO > 0");
                    table.CheckConstraint("CK_LINEA_MONTOS", "MONTO_MAXIMO >= MONTO_MINIMO");
                    table.CheckConstraint("CK_LINEA_SEGURO", "SEGURO_TASA_MENSUAL >= 0");
                    table.CheckConstraint("CK_LINEA_TASA", "TASA >= 0 AND TASA < 1");
                    table.ForeignKey(
                        name: "FK_LINEA_VERSION",
                        column: x => x.LINEA_CODIGO,
                        principalSchema: "MS08",
                        principalTable: "LINEA_CREDITO",
                        principalColumn: "CODIGO",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LINEA_PALABRA_CLAVE",
                schema: "MS08",
                columns: table => new
                {
                    PALABRA = table.Column<string>(type: "NVARCHAR2(60)", maxLength: 60, nullable: false),
                    ID_LINEA_VERSION = table.Column<Guid>(type: "RAW(16)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LINEA_PALABRA_CLAVE", x => new { x.ID_LINEA_VERSION, x.PALABRA });
                    table.ForeignKey(
                        name: "FK_LINEA_PALABRA_CLAVE_LINEA_CREDITO_VERSION_ID_LINEA_VERSION",
                        column: x => x.ID_LINEA_VERSION,
                        principalSchema: "MS08",
                        principalTable: "LINEA_CREDITO_VERSION",
                        principalColumn: "ID_LINEA_VERSION",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LINEA_PLAZO",
                schema: "MS08",
                columns: table => new
                {
                    PLAZO_MESES = table.Column<int>(type: "NUMBER(5)", precision: 5, nullable: false),
                    ID_LINEA_VERSION = table.Column<Guid>(type: "RAW(16)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LINEA_PLAZO", x => new { x.ID_LINEA_VERSION, x.PLAZO_MESES });
                    table.CheckConstraint("CK_LINEA_PLAZO", "PLAZO_MESES > 0");
                    table.ForeignKey(
                        name: "FK_LINEA_PLAZO_LINEA_CREDITO_VERSION_ID_LINEA_VERSION",
                        column: x => x.ID_LINEA_VERSION,
                        principalSchema: "MS08",
                        principalTable: "LINEA_CREDITO_VERSION",
                        principalColumn: "ID_LINEA_VERSION",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LINEA_REQUISITO",
                schema: "MS08",
                columns: table => new
                {
                    TIPO = table.Column<string>(type: "VARCHAR2(10)", unicode: false, maxLength: 10, nullable: false),
                    ORDEN = table.Column<int>(type: "NUMBER(5)", precision: 5, nullable: false),
                    ID_LINEA_VERSION = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DESCRIPCION = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LINEA_REQUISITO", x => new
                    {
                        x.ID_LINEA_VERSION,
                        x.TIPO,
                        x.ORDEN,
                    });
                    table.CheckConstraint("CK_REQUISITO_ORDEN", "ORDEN > 0");
                    table.CheckConstraint("CK_REQUISITO_TIPO", "TIPO IN (''LINEA'', ''AFILIACION'')");
                    table.ForeignKey(
                        name: "FK_LINEA_REQUISITO_LINEA_CREDITO_VERSION_ID_LINEA_VERSION",
                        column: x => x.ID_LINEA_VERSION,
                        principalSchema: "MS08",
                        principalTable: "LINEA_CREDITO_VERSION",
                        principalColumn: "ID_LINEA_VERSION",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "UQ_LINEA_VERSION",
                schema: "MS08",
                table: "LINEA_CREDITO_VERSION",
                columns: new[] { "LINEA_CODIGO", "VERSION" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS08",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );

            // DAT-02 ux_linea_vigente: una sola versión vigente por línea.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX MS08.UX_LINEA_VIGENTE ON MS08.LINEA_CREDITO_VERSION (CASE WHEN VIGENTE = 1 THEN LINEA_CODIGO END)"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "INBOX", schema: "MS08");

            migrationBuilder.DropTable(name: "LINEA_PALABRA_CLAVE", schema: "MS08");

            migrationBuilder.DropTable(name: "LINEA_PLAZO", schema: "MS08");

            migrationBuilder.DropTable(name: "LINEA_REQUISITO", schema: "MS08");

            migrationBuilder.DropTable(name: "LINEA_TASA", schema: "MS08");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS08");

            migrationBuilder.DropTable(name: "LINEA_CREDITO_VERSION", schema: "MS08");

            migrationBuilder.DropTable(name: "LINEA_CREDITO", schema: "MS08");
        }
    }
}
