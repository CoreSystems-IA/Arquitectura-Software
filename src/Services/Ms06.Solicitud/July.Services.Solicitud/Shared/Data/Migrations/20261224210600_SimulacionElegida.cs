using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Solicitudes.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class SimulacionElegida : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ID_SIMULACION_ELEGIDA",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                type: "RAW(16)",
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "ID_SIMULACION_ELEGIDA", schema: "MS06", table: "SOLICITUD_CREDITO");
        }
    }
}
