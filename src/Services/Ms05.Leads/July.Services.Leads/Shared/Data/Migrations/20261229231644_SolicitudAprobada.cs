using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Leads.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class SolicitudAprobada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SOLICITUD_APROBADA",
                schema: "MS05",
                table: "LEAD",
                type: "BOOLEAN",
                nullable: false,
                defaultValue: false
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "SOLICITUD_APROBADA", schema: "MS05", table: "LEAD");
        }
    }
}
