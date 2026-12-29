using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Auditoria.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS14");

            migrationBuilder.CreateTable(
                name: "EVENTO",
                schema: "MS14",
                columns: table => new
                {
                    ID_EVENTO = table
                        .Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    SECUENCIA = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    OCURRIDO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(6) WITH TIME ZONE", nullable: false),
                    ENTIDAD = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: false),
                    ID_ENTIDAD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATRIBUTO = table.Column<string>(type: "NVARCHAR2(60)", maxLength: 60, nullable: false),
                    VALOR_ANTERIOR = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    VALOR_NUEVO = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    METODO = table.Column<string>(type: "VARCHAR2(80)", unicode: false, maxLength: 80, nullable: false),
                    PASO = table.Column<string>(type: "NVARCHAR2(12)", maxLength: 12, nullable: true),
                    CAPACIDAD = table.Column<string>(
                        type: "VARCHAR2(10)",
                        unicode: false,
                        maxLength: 10,
                        nullable: true
                    ),
                    AGENTE_TIPO = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: false
                    ),
                    ID_COLABORADOR = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ID_MENSAJE_ORIGEN = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    HASH_ANTERIOR = table.Column<byte[]>(type: "RAW(32)", maxLength: 32, nullable: true),
                    HASH = table.Column<byte[]>(type: "RAW(32)", maxLength: 32, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EVENTO", x => x.ID_EVENTO);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS14",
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
                schema: "MS14",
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
                name: "VINCULO",
                schema: "MS14",
                columns: table => new
                {
                    ENTIDAD = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: false),
                    ID_ENTIDAD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENTIDAD_PADRE = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: false),
                    ID_PADRE = table.Column<Guid>(type: "RAW(16)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VINCULO", x => new
                    {
                        x.ENTIDAD,
                        x.ID_ENTIDAD,
                        x.ENTIDAD_PADRE,
                        x.ID_PADRE,
                    });
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EVENTO_EMBUDO",
                schema: "MS14",
                table: "EVENTO",
                columns: new[] { "ENTIDAD", "ATRIBUTO", "OCURRIDO_EN" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EVENTO_ENTIDAD",
                schema: "MS14",
                table: "EVENTO",
                columns: new[] { "ID_ENTIDAD", "ENTIDAD", "ATRIBUTO", "SECUENCIA" }
            );

            migrationBuilder.CreateIndex(
                name: "UQ_EVENTO_SECUENCIA",
                schema: "MS14",
                table: "EVENTO",
                column: "SECUENCIA",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS14",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_VINCULO_PADRE",
                schema: "MS14",
                table: "VINCULO",
                columns: new[] { "ID_PADRE", "ENTIDAD_PADRE" }
            );

            // Lo de DAT-02 que EF no sabe declarar: checks de la bitácora y solo inserción (C2).
            migrationBuilder.Sql(
                """
                ALTER TABLE "MS14"."EVENTO" ADD CONSTRAINT "CK_EVENTO_COLABORADOR" CHECK (
                    ("AGENTE_TIPO" = 'COLABORADOR' AND "ID_COLABORADOR" IS NOT NULL)
                    OR ("AGENTE_TIPO" <> 'COLABORADOR' AND "ID_COLABORADOR" IS NULL))
                """
            );
            migrationBuilder.Sql(
                """
                ALTER TABLE "MS14"."EVENTO" ADD CONSTRAINT "CK_EVENTO_CAPACIDAD"
                    CHECK (REGEXP_LIKE("CAPACIDAD", '^[1-3]\.[1-3]\.[1-2]\.[1-3]$'))
                """
            );
            migrationBuilder.Sql(
                """
                CREATE TRIGGER "MS14"."TG_EVENTO_INALTERABLE" BEFORE UPDATE OR DELETE ON "MS14"."EVENTO"
                BEGIN
                    RAISE_APPLICATION_ERROR(-20001, 'La bitácora de eventos es de solo inserción');
                END;
                """
            );
            // Oracle no dispara triggers de tabla con TRUNCATE: hace falta uno de esquema.
            migrationBuilder.Sql(
                """
                CREATE TRIGGER "MS14"."TG_EVENTO_SIN_TRUNCATE" BEFORE TRUNCATE ON SCHEMA
                BEGIN
                    IF ora_dict_obj_name = 'EVENTO' THEN
                        RAISE_APPLICATION_ERROR(-20001, 'La bitácora de eventos es de solo inserción');
                    END IF;
                END;
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP TRIGGER "MS14"."TG_EVENTO_SIN_TRUNCATE" """);

            migrationBuilder.DropTable(name: "EVENTO", schema: "MS14");

            migrationBuilder.DropTable(name: "INBOX", schema: "MS14");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS14");

            migrationBuilder.DropTable(name: "VINCULO", schema: "MS14");
        }
    }
}
