using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Agenda.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Recordatorio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FECHA_RECORDATORIO",
                schema: "MS10",
                table: "CITA",
                type: "TIMESTAMP(7)",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "PROXIMO_AVISO_EN",
                schema: "MS10",
                table: "CITA",
                type: "TIMESTAMP(7)",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RECORDATORIO_ENVIADO_EN",
                schema: "MS10",
                table: "CITA",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "ASESOR_LEAD",
                schema: "MS10",
                columns: table => new
                {
                    ID_LEAD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_ASESOR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ASIGNADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ASESOR_LEAD", x => x.ID_LEAD);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CITA_PROXIMO_AVISO",
                schema: "MS10",
                table: "CITA",
                column: "PROXIMO_AVISO_EN"
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_CITA_RECORDATORIO",
                schema: "MS10",
                table: "CITA",
                sql: "FECHA_RECORDATORIO IS NULL OR FECHA_RECORDATORIO < FECHA_HORA"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ASESOR_LEAD", schema: "MS10");

            migrationBuilder.DropIndex(name: "IX_CITA_PROXIMO_AVISO", schema: "MS10", table: "CITA");

            migrationBuilder.DropCheckConstraint(name: "CK_CITA_RECORDATORIO", schema: "MS10", table: "CITA");

            migrationBuilder.DropColumn(name: "FECHA_RECORDATORIO", schema: "MS10", table: "CITA");

            migrationBuilder.DropColumn(name: "PROXIMO_AVISO_EN", schema: "MS10", table: "CITA");

            migrationBuilder.DropColumn(name: "RECORDATORIO_ENVIADO_EN", schema: "MS10", table: "CITA");
        }
    }
}
