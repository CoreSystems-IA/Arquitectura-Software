using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Conversaciones.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class RetiroPendiente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RETIRO_PENDIENTE",
                schema: "MS02",
                columns: table => new
                {
                    CLAVE = table.Column<string>(type: "VARCHAR2(64)", unicode: false, maxLength: 64, nullable: false),
                    CANAL = table.Column<string>(type: "VARCHAR2(10)", unicode: false, maxLength: 10, nullable: false),
                    TELEFONO_CIFRADO = table.Column<string>(
                        type: "VARCHAR2(256)",
                        unicode: false,
                        maxLength: 256,
                        nullable: true
                    ),
                    RECIBIDO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RETIRO_PENDIENTE", x => x.CLAVE);
                    table.CheckConstraint("CK_RETIRO_PENDIENTE_CANAL", "CANAL IN (''WHATSAPP'', ''WEB'')");
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "RETIRO_PENDIENTE", schema: "MS02");
        }
    }
}
