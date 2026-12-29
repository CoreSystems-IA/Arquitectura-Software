using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Leads.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class CierreLead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MOTIVO_CIERRE",
                schema: "MS05",
                table: "LEAD",
                type: "NVARCHAR2(300)",
                maxLength: 300,
                nullable: true
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_LEAD_MOTIVO",
                schema: "MS05",
                table: "LEAD",
                sql: "ESTADO <> 'PERDIDO' OR MOTIVO_CIERRE IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "CK_LEAD_MOTIVO", schema: "MS05", table: "LEAD");

            migrationBuilder.DropColumn(name: "MOTIVO_CIERRE", schema: "MS05", table: "LEAD");
        }
    }
}
