using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Conversaciones.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class CitaPorConfirmar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ID_CITA_POR_CONFIRMAR",
                schema: "MS02",
                table: "CONVERSACION",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PASO_CITA",
                schema: "MS02",
                table: "CONVERSACION",
                type: "NVARCHAR2(12)",
                maxLength: 12,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "ID_CITA_POR_CONFIRMAR", schema: "MS02", table: "CONVERSACION");

            migrationBuilder.DropColumn(name: "PASO_CITA", schema: "MS02", table: "CONVERSACION");
        }
    }
}
