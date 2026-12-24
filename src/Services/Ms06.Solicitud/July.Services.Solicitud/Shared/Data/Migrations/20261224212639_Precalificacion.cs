using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Solicitudes.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Precalificacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CAPACIDAD_PAGO",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                type: "DECIMAL(14,2)",
                precision: 14,
                scale: 2,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ID_REGLA_PRECALIFICACION",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "NUMERO_CASO_REVISION",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PRECALIFICADO_EN",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "RESULTADO",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                type: "VARCHAR2(20)",
                unicode: false,
                maxLength: 20,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "RESULTADO_CONDICIONADO",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                type: "BOOLEAN",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SIMULACION_ELEGIDA_EN",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "VERSION_REGLAS",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "SOLICITUD_FACTOR",
                schema: "MS06",
                columns: table => new
                {
                    ORDEN = table.Column<int>(type: "NUMBER(5)", precision: 5, nullable: false),
                    ID_SOLICITUD = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DESCRIPCION = table.Column<string>(type: "NVARCHAR2(300)", maxLength: 300, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SOLICITUD_FACTOR", x => new { x.ID_SOLICITUD, x.ORDEN });
                    table.CheckConstraint("CK_FACTOR_ORDEN", "ORDEN > 0");
                    table.ForeignKey(
                        name: "FK_SOLICITUD_FACTOR_SOLICITUD_CREDITO_ID_SOLICITUD",
                        column: x => x.ID_SOLICITUD,
                        principalSchema: "MS06",
                        principalTable: "SOLICITUD_CREDITO",
                        principalColumn: "ID_SOLICITUD",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "UQ_SOLICITUD_CASO_REVISION",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                column: "NUMERO_CASO_REVISION",
                unique: true
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_SOLICITUD_CAPACIDAD",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                sql: "CAPACIDAD_PAGO >= 0"
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_SOLICITUD_PRECALIFICACION",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                sql: "RESULTADO IS NULL OR (CAPACIDAD_PAGO IS NOT NULL AND ID_SIMULACION_ELEGIDA IS NOT NULL AND ID_REGLA_PRECALIFICACION IS NOT NULL AND PRECALIFICADO_EN IS NOT NULL)"
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_SOLICITUD_RESOLUCION",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                sql: "ESTADO NOT IN ('EN_RESOLUCION', 'APROBADA', 'NEGADA') OR (RESULTADO IS NOT NULL AND RESULTADO IN ('APTO', 'A_REVISAR'))"
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_SOLICITUD_RESULTADO",
                schema: "MS06",
                table: "SOLICITUD_CREDITO",
                sql: "RESULTADO IN ('APTO', 'NO_APTO', 'A_REVISAR')"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "SOLICITUD_FACTOR", schema: "MS06");

            migrationBuilder.DropIndex(name: "UQ_SOLICITUD_CASO_REVISION", schema: "MS06", table: "SOLICITUD_CREDITO");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SOLICITUD_CAPACIDAD",
                schema: "MS06",
                table: "SOLICITUD_CREDITO"
            );

            migrationBuilder.DropCheckConstraint(
                name: "CK_SOLICITUD_PRECALIFICACION",
                schema: "MS06",
                table: "SOLICITUD_CREDITO"
            );

            migrationBuilder.DropCheckConstraint(
                name: "CK_SOLICITUD_RESOLUCION",
                schema: "MS06",
                table: "SOLICITUD_CREDITO"
            );

            migrationBuilder.DropCheckConstraint(
                name: "CK_SOLICITUD_RESULTADO",
                schema: "MS06",
                table: "SOLICITUD_CREDITO"
            );

            migrationBuilder.DropColumn(name: "CAPACIDAD_PAGO", schema: "MS06", table: "SOLICITUD_CREDITO");

            migrationBuilder.DropColumn(name: "ID_REGLA_PRECALIFICACION", schema: "MS06", table: "SOLICITUD_CREDITO");

            migrationBuilder.DropColumn(name: "NUMERO_CASO_REVISION", schema: "MS06", table: "SOLICITUD_CREDITO");

            migrationBuilder.DropColumn(name: "PRECALIFICADO_EN", schema: "MS06", table: "SOLICITUD_CREDITO");

            migrationBuilder.DropColumn(name: "RESULTADO", schema: "MS06", table: "SOLICITUD_CREDITO");

            migrationBuilder.DropColumn(name: "RESULTADO_CONDICIONADO", schema: "MS06", table: "SOLICITUD_CREDITO");

            migrationBuilder.DropColumn(name: "SIMULACION_ELEGIDA_EN", schema: "MS06", table: "SOLICITUD_CREDITO");

            migrationBuilder.DropColumn(name: "VERSION_REGLAS", schema: "MS06", table: "SOLICITUD_CREDITO");
        }
    }
}
