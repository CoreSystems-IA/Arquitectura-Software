using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Agenda.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class CierreLead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CERRADO_EN",
                schema: "MS10",
                table: "ASESOR_LEAD",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "CERRADO_EN", schema: "MS10", table: "ASESOR_LEAD");
        }
    }
}
