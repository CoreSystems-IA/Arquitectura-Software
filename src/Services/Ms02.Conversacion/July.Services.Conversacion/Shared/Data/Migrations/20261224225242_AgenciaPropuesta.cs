using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Conversaciones.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class AgenciaPropuesta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AGENCIA_PROPUESTA",
                schema: "MS02",
                table: "CONVERSACION",
                type: "VARCHAR2(10)",
                unicode: false,
                maxLength: 10,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "AGENCIA_PROPUESTA", schema: "MS02", table: "CONVERSACION");
        }
    }
}
