using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Leads.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Reactivacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "INTENTOS_REACTIVACION",
                schema: "MS05",
                table: "LEAD",
                type: "NUMBER(5)",
                precision: 5,
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_LEAD_INTENTOS",
                schema: "MS05",
                table: "LEAD",
                sql: "INTENTOS_REACTIVACION >= 0"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "CK_LEAD_INTENTOS", schema: "MS05", table: "LEAD");

            migrationBuilder.DropColumn(name: "INTENTOS_REACTIVACION", schema: "MS05", table: "LEAD");
        }
    }
}
