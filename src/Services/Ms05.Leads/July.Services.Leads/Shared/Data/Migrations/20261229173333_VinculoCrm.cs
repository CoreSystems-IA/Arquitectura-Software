using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Leads.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class VinculoCrm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CRM_SINCRONIZADO_EN",
                schema: "MS05",
                table: "LEAD",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ID_CRM",
                schema: "MS05",
                table: "LEAD",
                type: "VARCHAR2(64)",
                unicode: false,
                maxLength: 64,
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "UQ_LEAD_ID_CRM",
                schema: "MS05",
                table: "LEAD",
                column: "ID_CRM",
                unique: true
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_LEAD_CRM",
                schema: "MS05",
                table: "LEAD",
                sql: "CRM_SINCRONIZADO_EN IS NULL OR ID_CRM IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "UQ_LEAD_ID_CRM", schema: "MS05", table: "LEAD");

            migrationBuilder.DropCheckConstraint(name: "CK_LEAD_CRM", schema: "MS05", table: "LEAD");

            migrationBuilder.DropColumn(name: "CRM_SINCRONIZADO_EN", schema: "MS05", table: "LEAD");

            migrationBuilder.DropColumn(name: "ID_CRM", schema: "MS05", table: "LEAD");
        }
    }
}
