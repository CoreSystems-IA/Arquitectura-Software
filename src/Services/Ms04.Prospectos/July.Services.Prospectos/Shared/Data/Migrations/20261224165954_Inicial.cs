using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace July.Services.Prospectos.Shared.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MS04");

            migrationBuilder.CreateTable(
                name: "INBOX",
                schema: "MS04",
                columns: table => new
                {
                    EventoId = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Consumidor = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    ProcesadoEn = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX", x => new { x.EventoId, x.Consumidor });
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX",
                schema: "MS04",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Tipo = table.Column<string>(type: "NVARCHAR2(300)", maxLength: 300, nullable: false),
                    ClaveEnrutamiento = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Contenido = table.Column<string>(type: "NCLOB", nullable: false),
                    Traceparent = table.Column<string>(type: "NVARCHAR2(55)", maxLength: 55, nullable: true),
                    OcurridoEn = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    PublicadoEn = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Intentos = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    UltimoError = table.Column<string>(type: "NVARCHAR2(2000)", maxLength: 2000, nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "PROSPECTO",
                schema: "MS04",
                columns: table => new
                {
                    ID_PROSPECTO = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CANAL = table.Column<string>(type: "VARCHAR2(20)", unicode: false, maxLength: 20, nullable: false),
                    NOMBRES_CIFRADO = table.Column<byte[]>(type: "RAW(2000)", nullable: true),
                    NOMBRES_ORIGEN = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true
                    ),
                    CEDULA_CIFRADA = table.Column<byte[]>(type: "RAW(2000)", nullable: true),
                    CEDULA_ORIGEN = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true
                    ),
                    TELEFONO_CIFRADO = table.Column<byte[]>(type: "RAW(2000)", nullable: true),
                    TELEFONO_ORIGEN = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true
                    ),
                    CORREO_CIFRADO = table.Column<byte[]>(type: "RAW(2000)", nullable: true),
                    CORREO_ORIGEN = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true
                    ),
                    CONDICION_SOCIO = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: false
                    ),
                    FECHA_INGRESO_SOCIO = table.Column<DateTime>(type: "DATE", nullable: true),
                    EDAD = table.Column<byte>(type: "NUMBER(3)", nullable: true),
                    ACTIVIDAD_REGISTRADA = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: true),
                    SOCIO_CONSULTADO_EN = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    CONSENTIMIENTO_ACEPTADO = table.Column<int>(type: "NUMBER(1)", nullable: false),
                    VERSION_AVISO = table.Column<string>(
                        type: "VARCHAR2(20)",
                        unicode: false,
                        maxLength: 20,
                        nullable: true
                    ),
                    FECHA_CONSENTIMIENTO = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    CREADO_EN = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    CEDULA_INDICE = table.Column<byte[]>(type: "RAW(32)", nullable: true),
                    TELEFONO_INDICE = table.Column<byte[]>(type: "RAW(32)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PROSPECTO", x => x.ID_PROSPECTO);
                    table.CheckConstraint(
                        "CK_CEDULA_ORIGEN",
                        "CEDULA_ORIGEN IN (''DECLARADO'', ''CORE'', ''VERIFICADO_AGENCIA'')"
                    );
                    table.CheckConstraint(
                        "CK_CORREO_ORIGEN",
                        "CORREO_ORIGEN IN (''DECLARADO'', ''CORE'', ''VERIFICADO_AGENCIA'')"
                    );
                    table.CheckConstraint(
                        "CK_NOMBRES_ORIGEN",
                        "NOMBRES_ORIGEN IN (''DECLARADO'', ''CORE'', ''VERIFICADO_AGENCIA'')"
                    );
                    table.CheckConstraint("CK_PROSPECTO_ACEPTADO", "CONSENTIMIENTO_ACEPTADO IN (0, 1)");
                    table.CheckConstraint("CK_PROSPECTO_CANAL", "CANAL IN (''WHATSAPP'', ''WEB'')");
                    table.CheckConstraint(
                        "CK_PROSPECTO_CEDULA",
                        "((CEDULA_CIFRADA IS NULL AND CEDULA_ORIGEN IS NULL) OR (CEDULA_CIFRADA IS NOT NULL AND CEDULA_ORIGEN IS NOT NULL)) AND ((CEDULA_CIFRADA IS NULL AND CEDULA_INDICE IS NULL) OR (CEDULA_CIFRADA IS NOT NULL AND CEDULA_INDICE IS NOT NULL))"
                    );
                    table.CheckConstraint(
                        "CK_PROSPECTO_CONDICION",
                        "CONDICION_SOCIO IN (''SOCIO'', ''NO_SOCIO'', ''POR_VERIFICAR'')"
                    );
                    table.CheckConstraint(
                        "CK_PROSPECTO_CONSENTIMIENTO",
                        "CONSENTIMIENTO_ACEPTADO = 0 OR (VERSION_AVISO IS NOT NULL AND FECHA_CONSENTIMIENTO IS NOT NULL)"
                    );
                    table.CheckConstraint(
                        "CK_PROSPECTO_CORREO",
                        "((CORREO_CIFRADO IS NULL AND CORREO_ORIGEN IS NULL) OR (CORREO_CIFRADO IS NOT NULL AND CORREO_ORIGEN IS NOT NULL))"
                    );
                    table.CheckConstraint("CK_PROSPECTO_EDAD", "EDAD BETWEEN 0 AND 120");
                    table.CheckConstraint(
                        "CK_PROSPECTO_NOMBRES",
                        "((NOMBRES_CIFRADO IS NULL AND NOMBRES_ORIGEN IS NULL) OR (NOMBRES_CIFRADO IS NOT NULL AND NOMBRES_ORIGEN IS NOT NULL))"
                    );
                    table.CheckConstraint(
                        "CK_PROSPECTO_SOCIO",
                        "CONDICION_SOCIO = ''SOCIO'' OR FECHA_INGRESO_SOCIO IS NULL"
                    );
                    table.CheckConstraint(
                        "CK_PROSPECTO_TELEFONO",
                        "((TELEFONO_CIFRADO IS NULL AND TELEFONO_ORIGEN IS NULL) OR (TELEFONO_CIFRADO IS NOT NULL AND TELEFONO_ORIGEN IS NOT NULL)) AND ((TELEFONO_CIFRADO IS NULL AND TELEFONO_INDICE IS NULL) OR (TELEFONO_CIFRADO IS NOT NULL AND TELEFONO_INDICE IS NOT NULL))"
                    );
                    table.CheckConstraint(
                        "CK_TELEFONO_ORIGEN",
                        "TELEFONO_ORIGEN IN (''DECLARADO'', ''CORE'', ''VERIFICADO_AGENCIA'')"
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_PublicadoEn_OcurridoEn",
                schema: "MS04",
                table: "OUTBOX",
                columns: new[] { "PublicadoEn", "OcurridoEn" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PROSPECTO_CEDULA",
                schema: "MS04",
                table: "PROSPECTO",
                column: "CEDULA_INDICE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PROSPECTO_TELEFONO",
                schema: "MS04",
                table: "PROSPECTO",
                column: "TELEFONO_INDICE"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "INBOX", schema: "MS04");

            migrationBuilder.DropTable(name: "OUTBOX", schema: "MS04");

            migrationBuilder.DropTable(name: "PROSPECTO", schema: "MS04");
        }
    }
}
