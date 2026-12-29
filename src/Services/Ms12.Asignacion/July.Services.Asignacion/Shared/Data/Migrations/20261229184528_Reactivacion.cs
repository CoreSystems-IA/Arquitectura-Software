using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Asignacion.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Reactivacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AGENCIA_CITA",
                schema: "MS12",
                table: "ASIGNACION",
                type: "NVARCHAR2(10)",
                maxLength: 10,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FECHA_CITA",
                schema: "MS12",
                table: "ASIGNACION",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ID_CITA",
                schema: "MS12",
                table: "ASIGNACION",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "INTENTOS_REACTIVACION",
                schema: "MS12",
                table: "ASIGNACION",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<bool>(
                name: "REACTIVACIONES_AGOTADAS",
                schema: "MS12",
                table: "ASIGNACION",
                type: "BOOLEAN",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "REACTIVAR_EN",
                schema: "MS12",
                table: "ASIGNACION",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SIN_RESPUESTA_EN",
                schema: "MS12",
                table: "ASIGNACION",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ASIGNACION_REACTIVAR",
                schema: "MS12",
                table: "ASIGNACION",
                column: "REACTIVAR_EN"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_ASIGNACION_REACTIVAR", schema: "MS12", table: "ASIGNACION");

            migrationBuilder.DropColumn(name: "AGENCIA_CITA", schema: "MS12", table: "ASIGNACION");

            migrationBuilder.DropColumn(name: "FECHA_CITA", schema: "MS12", table: "ASIGNACION");

            migrationBuilder.DropColumn(name: "ID_CITA", schema: "MS12", table: "ASIGNACION");

            migrationBuilder.DropColumn(name: "INTENTOS_REACTIVACION", schema: "MS12", table: "ASIGNACION");

            migrationBuilder.DropColumn(name: "REACTIVACIONES_AGOTADAS", schema: "MS12", table: "ASIGNACION");

            migrationBuilder.DropColumn(name: "REACTIVAR_EN", schema: "MS12", table: "ASIGNACION");

            migrationBuilder.DropColumn(name: "SIN_RESPUESTA_EN", schema: "MS12", table: "ASIGNACION");
        }
    }
}
