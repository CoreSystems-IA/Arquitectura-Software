using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Solicitudes.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class ResolucionSolicitud : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ASESOR_LEAD",
                schema: "MS06",
                columns: table => new
                {
                    ID_LEAD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ID_ASESOR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ASIGNADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ASESOR_LEAD", x => x.ID_LEAD);
                }
            );

            migrationBuilder.CreateTable(
                name: "SOLICITUD_DOCUMENTO",
                schema: "MS06",
                columns: table => new
                {
                    DOCUMENTO = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: false),
                    ID_SOLICITUD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RECIBIDO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    REGISTRADO_POR = table.Column<Guid>(type: "RAW(16)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SOLICITUD_DOCUMENTO", x => new { x.ID_SOLICITUD, x.DOCUMENTO });
                    table.ForeignKey(
                        name: "FK_SOLICITUD_DOCUMENTO_SOLICITUD_CREDITO_ID_SOLICITUD",
                        column: x => x.ID_SOLICITUD,
                        principalSchema: "MS06",
                        principalTable: "SOLICITUD_CREDITO",
                        principalColumn: "ID_SOLICITUD",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ASESOR_LEAD", schema: "MS06");

            migrationBuilder.DropTable(name: "SOLICITUD_DOCUMENTO", schema: "MS06");
        }
    }
}
