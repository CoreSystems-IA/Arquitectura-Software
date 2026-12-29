using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Entrega.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class SincronizacionCrm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ESTADO_LEAD",
                schema: "MS11",
                table: "FICHA_LEAD",
                type: "VARCHAR2(20)",
                unicode: false,
                maxLength: 20,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "SINCRONIZACION_CRM",
                schema: "MS11",
                columns: table => new
                {
                    ID_LEAD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REVISION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VERSION_DATOS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ESTADO = table.Column<string>(type: "VARCHAR2(20)", unicode: false, maxLength: 20, nullable: false),
                    HUELLA = table.Column<byte[]>(type: "RAW(32)", nullable: true),
                    ID_CRM = table.Column<string>(type: "VARCHAR2(64)", unicode: false, maxLength: 64, nullable: true),
                    ID_CRM_COMPARTIDO = table.Column<string>(
                        type: "VARCHAR2(64)",
                        unicode: false,
                        maxLength: 64,
                        nullable: true
                    ),
                    INTENTOS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PROXIMO_INTENTO = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    EN_VUELO_HASTA = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    SINCRONIZADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    ACTUALIZADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SINCRONIZACION_CRM", x => x.ID_LEAD);
                    table.CheckConstraint(
                        "CK_SINCRONIZACION_ESTADO",
                        "ESTADO IN (''PENDIENTE'', ''SINCRONIZADO'', ''FALLIDO'', ''CANCELADO'')"
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_FICHA_PROSPECTO",
                schema: "MS11",
                table: "FICHA_LEAD",
                column: "ID_PROSPECTO"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SINCRONIZACION_PENDIENTE",
                schema: "MS11",
                table: "SINCRONIZACION_CRM",
                columns: new[] { "ESTADO", "PROXIMO_INTENTO" }
            );

            migrationBuilder.CreateIndex(
                name: "UQ_SINCRONIZACION_ID_CRM",
                schema: "MS11",
                table: "SINCRONIZACION_CRM",
                column: "ID_CRM",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "SINCRONIZACION_CRM", schema: "MS11");

            migrationBuilder.DropIndex(name: "IX_FICHA_PROSPECTO", schema: "MS11", table: "FICHA_LEAD");

            migrationBuilder.DropColumn(name: "ESTADO_LEAD", schema: "MS11", table: "FICHA_LEAD");
        }
    }
}
