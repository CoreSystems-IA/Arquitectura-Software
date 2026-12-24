using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Conversaciones.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class CampoPorCorregir : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CAMPO_POR_CORREGIR",
                schema: "MS02",
                table: "CONVERSACION",
                type: "VARCHAR2(20)",
                unicode: false,
                maxLength: 20,
                nullable: true
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_CONVERSACION_CAMPO",
                schema: "MS02",
                table: "CONVERSACION",
                // Fuera de CreateTable el proveedor no lo mete en EXECUTE IMMEDIATE: comillas simples.
                sql: "CAMPO_POR_CORREGIR IN ('MONTO', 'PLAZO', 'DESTINO', 'NOMBRES', 'CEDULA', 'CORREO', 'TELEFONO', 'INGRESOS_MENSUALES', 'ACTIVIDAD_ECONOMICA')"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "CK_CONVERSACION_CAMPO", schema: "MS02", table: "CONVERSACION");

            migrationBuilder.DropColumn(name: "CAMPO_POR_CORREGIR", schema: "MS02", table: "CONVERSACION");
        }
    }
}
