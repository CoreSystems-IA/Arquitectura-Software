using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Entrega.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Reactivacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CITA_CONFIRMADA_EN",
                schema: "MS11",
                table: "FICHA_LEAD",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "REACTIVACIONES_AGOTADAS_EN",
                schema: "MS11",
                table: "FICHA_LEAD",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "CITA_CONFIRMADA_EN", schema: "MS11", table: "FICHA_LEAD");

            migrationBuilder.DropColumn(name: "REACTIVACIONES_AGOTADAS_EN", schema: "MS11", table: "FICHA_LEAD");
        }
    }
}
