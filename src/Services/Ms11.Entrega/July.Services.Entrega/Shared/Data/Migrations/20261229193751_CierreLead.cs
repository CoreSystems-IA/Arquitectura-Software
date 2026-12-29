using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Entrega.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class CierreLead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CIERRE_AVISADO_EN",
                schema: "MS11",
                table: "SINCRONIZACION_CRM",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CERRADO_EN",
                schema: "MS11",
                table: "FICHA_LEAD",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "MOTIVO_CIERRE_CIFRADO",
                schema: "MS11",
                table: "FICHA_LEAD",
                type: "BLOB",
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "CIERRE_AVISADO_EN", schema: "MS11", table: "SINCRONIZACION_CRM");

            migrationBuilder.DropColumn(name: "CERRADO_EN", schema: "MS11", table: "FICHA_LEAD");

            migrationBuilder.DropColumn(name: "MOTIVO_CIERRE_CIFRADO", schema: "MS11", table: "FICHA_LEAD");
        }
    }
}
