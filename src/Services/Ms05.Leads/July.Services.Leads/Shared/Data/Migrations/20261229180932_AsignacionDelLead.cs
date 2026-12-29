using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Leads.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class AsignacionDelLead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ID_REGLA_ENRUTAMIENTO",
                schema: "MS05",
                table: "LEAD",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_LEAD_ASIGNACION",
                schema: "MS05",
                table: "LEAD",
                sql: "(ID_ASESOR IS NULL AND FECHA_ASIGNACION IS NULL AND ID_REGLA_ENRUTAMIENTO IS NULL) OR (ID_ASESOR IS NOT NULL AND FECHA_ASIGNACION IS NOT NULL AND ID_REGLA_ENRUTAMIENTO IS NOT NULL)"
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_LEAD_ESTADO_ASESOR",
                schema: "MS05",
                table: "LEAD",
                sql: "ESTADO NOT IN ('ASIGNADO', 'EN_GESTION') OR ID_ASESOR IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "CK_LEAD_ASIGNACION", schema: "MS05", table: "LEAD");

            migrationBuilder.DropCheckConstraint(name: "CK_LEAD_ESTADO_ASESOR", schema: "MS05", table: "LEAD");

            migrationBuilder.DropColumn(name: "ID_REGLA_ENRUTAMIENTO", schema: "MS05", table: "LEAD");
        }
    }
}
