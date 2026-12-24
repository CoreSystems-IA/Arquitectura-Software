using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Conversaciones.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class IndiceAbandono : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_CONVERSACION_ABANDONO",
                schema: "MS02",
                table: "CONVERSACION",
                columns: new[] { "ESTADO", "FECHA_ULTIMA_ACTIVIDAD" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_CONVERSACION_ABANDONO", schema: "MS02", table: "CONVERSACION");
        }
    }
}
