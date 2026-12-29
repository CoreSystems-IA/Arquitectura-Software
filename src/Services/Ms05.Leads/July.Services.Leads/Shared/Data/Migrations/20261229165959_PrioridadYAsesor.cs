using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Leads.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class PrioridadYAsesor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FECHA_ASIGNACION",
                schema: "MS05",
                table: "LEAD",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ID_ASESOR",
                schema: "MS05",
                table: "LEAD",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ID_REGLA_PRIORIDAD",
                schema: "MS05",
                table: "LEAD",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PRIORIDAD",
                schema: "MS05",
                table: "LEAD",
                type: "VARCHAR2(10)",
                unicode: false,
                maxLength: 10,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PRIORIDAD_EN",
                schema: "MS05",
                table: "LEAD",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.CreateIndex(name: "IX_LEAD_ASESOR", schema: "MS05", table: "LEAD", column: "ID_ASESOR");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LEAD_PRIORIDAD",
                schema: "MS05",
                table: "LEAD",
                sql: "(PRIORIDAD IS NULL AND ID_REGLA_PRIORIDAD IS NULL) OR (PRIORIDAD IS NOT NULL AND ID_REGLA_PRIORIDAD IS NOT NULL)"
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_LEAD_PRIORIDAD_VALOR",
                schema: "MS05",
                table: "LEAD",
                // A mano: fuera de CreateTable el proveedor no mete el CHECK en un literal; las comillas van simples.
                sql: "PRIORIDAD IN ('CALIENTE', 'TIBIO', 'FRIO')"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_LEAD_ASESOR", schema: "MS05", table: "LEAD");

            migrationBuilder.DropCheckConstraint(name: "CK_LEAD_PRIORIDAD", schema: "MS05", table: "LEAD");

            migrationBuilder.DropCheckConstraint(name: "CK_LEAD_PRIORIDAD_VALOR", schema: "MS05", table: "LEAD");

            migrationBuilder.DropColumn(name: "FECHA_ASIGNACION", schema: "MS05", table: "LEAD");

            migrationBuilder.DropColumn(name: "ID_ASESOR", schema: "MS05", table: "LEAD");

            migrationBuilder.DropColumn(name: "ID_REGLA_PRIORIDAD", schema: "MS05", table: "LEAD");

            migrationBuilder.DropColumn(name: "PRIORIDAD", schema: "MS05", table: "LEAD");

            migrationBuilder.DropColumn(name: "PRIORIDAD_EN", schema: "MS05", table: "LEAD");
        }
    }
}
