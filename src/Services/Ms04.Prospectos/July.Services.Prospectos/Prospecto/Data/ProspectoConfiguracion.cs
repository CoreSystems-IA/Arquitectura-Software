using July.BuildingBlocks.Security.Cifrado;
using July.Services.Prospectos.Models;
using July.Services.Prospectos.ValueObjects;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace July.Services.Prospectos.Data;

/// <summary>Tabla <c>prospecto</c> de DAT-02 en Oracle. Nombres, cédula, teléfono y correo van cifrados.</summary>
public sealed class ProspectoConfiguracion(CifradorColumna cifrador) : IEntityTypeConfiguration<Prospecto>
{
    public const string CedulaIndice = "CedulaIndice";
    public const string TelefonoIndice = "TelefonoIndice";

    private static readonly string[] DatosConOrigen = ["NOMBRES", "CEDULA", "TELEFONO", "CORREO"];

    public void Configure(EntityTypeBuilder<Prospecto> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PROSPECTO", t =>
        {
            t.HasCheckConstraint("CK_PROSPECTO_CANAL", $"CANAL IN ({Valores<TipoCanal>()})");
            t.HasCheckConstraint("CK_PROSPECTO_CONDICION", $"CONDICION_SOCIO IN ({Valores<CondicionSocio>()})");
            foreach (var dato in DatosConOrigen)
            {
                t.HasCheckConstraint($"CK_{dato}_ORIGEN", $"{dato}_ORIGEN IN ({Valores<OrigenDato>()})");
            }

            t.HasCheckConstraint("CK_PROSPECTO_NOMBRES", Juntas("NOMBRES_CIFRADO", "NOMBRES_ORIGEN"));
            t.HasCheckConstraint(
                "CK_PROSPECTO_CEDULA",
                $"{Juntas("CEDULA_CIFRADA", "CEDULA_ORIGEN")} AND {Juntas("CEDULA_CIFRADA", "CEDULA_INDICE")}"
            );
            t.HasCheckConstraint(
                "CK_PROSPECTO_TELEFONO",
                $"{Juntas("TELEFONO_CIFRADO", "TELEFONO_ORIGEN")} AND {Juntas("TELEFONO_CIFRADO", "TELEFONO_INDICE")}"
            );
            t.HasCheckConstraint("CK_PROSPECTO_CORREO", Juntas("CORREO_CIFRADO", "CORREO_ORIGEN"));
            t.HasCheckConstraint("CK_PROSPECTO_EDAD", "EDAD BETWEEN 0 AND 120");
            t.HasCheckConstraint(
                "CK_PROSPECTO_CONSENTIMIENTO",
                "CONSENTIMIENTO_ACEPTADO = 0 OR (VERSION_AVISO IS NOT NULL AND FECHA_CONSENTIMIENTO IS NOT NULL)"
            );
            t.HasCheckConstraint("CK_PROSPECTO_ACEPTADO", "CONSENTIMIENTO_ACEPTADO IN (0, 1)");
            t.HasCheckConstraint(
                "CK_PROSPECTO_SOCIO",
                $"CONDICION_SOCIO = {Literal(CondicionSocio.Socio)} OR FECHA_INGRESO_SOCIO IS NULL"
            );
        });

        var cifrado = new ValueConverter<string, byte[]>(
            texto => cifrador.Cifrar(texto),
            bytes => cifrador.Descifrar(bytes)
        );

        builder.HasKey(p => p.IdProspecto);
        builder.Property(p => p.IdProspecto).HasColumnName("ID_PROSPECTO").ValueGeneratedNever();
        builder
            .Property(p => p.Canal)
            .HasColumnName("CANAL")
            .HasConversion(Texto<TipoCanal>())
            .HasMaxLength(20)
            .IsUnicode(false);
        Cifrada(p => p.Nombres, "NOMBRES_CIFRADO");
        Origen(p => p.NombresOrigen, "NOMBRES_ORIGEN");
        Cifrada(p => p.Cedula, "CEDULA_CIFRADA");
        Indice(CedulaIndice, "CEDULA_INDICE", "IX_PROSPECTO_CEDULA");
        Origen(p => p.CedulaOrigen, "CEDULA_ORIGEN");
        Cifrada(p => p.Telefono, "TELEFONO_CIFRADO");
        Indice(TelefonoIndice, "TELEFONO_INDICE", "IX_PROSPECTO_TELEFONO");
        Origen(p => p.TelefonoOrigen, "TELEFONO_ORIGEN");
        Cifrada(p => p.Correo, "CORREO_CIFRADO");
        Origen(p => p.CorreoOrigen, "CORREO_ORIGEN");
        builder
            .Property(p => p.CondicionSocio)
            .HasColumnName("CONDICION_SOCIO")
            .HasConversion(Texto<CondicionSocio>())
            .HasMaxLength(20)
            .IsUnicode(false);
        // El proveedor de Oracle guardaría DateOnly como texto.
        builder
            .Property(p => p.FechaIngresoSocio)
            .HasColumnName("FECHA_INGRESO_SOCIO")
            .HasConversion(fecha => fecha!.Value.ToDateTime(TimeOnly.MinValue), valor => DateOnly.FromDateTime(valor))
            .HasColumnType("DATE");
        builder.Property(p => p.Edad).HasColumnName("EDAD").HasColumnType("NUMBER(3)");
        builder.Property(p => p.ActividadRegistrada).HasColumnName("ACTIVIDAD_REGISTRADA").HasMaxLength(150);
        builder.Property(p => p.SocioConsultadoEn).HasColumnName("SOCIO_CONSULTADO_EN");
        builder
            .Property(p => p.ConsentimientoAceptado)
            .HasColumnName("CONSENTIMIENTO_ACEPTADO")
            .HasConversion<int>()
            .HasColumnType("NUMBER(1)");
        builder
            .Property(p => p.VersionAviso)
            .HasColumnName("VERSION_AVISO")
            .HasMaxLength(Formatos.LargoVersionAviso)
            .IsUnicode(false);
        builder.Property(p => p.FechaConsentimiento).HasColumnName("FECHA_CONSENTIMIENTO");
        builder.Property(p => p.CreadoEn).HasColumnName("CREADO_EN");

        void Cifrada(System.Linq.Expressions.Expression<Func<Prospecto, string?>> propiedad, string columna) =>
            builder
                .Property(propiedad)
                .HasColumnName(columna)
                .HasConversion((ValueConverter)cifrado)
                .HasColumnType("RAW(2000)");

        void Origen(System.Linq.Expressions.Expression<Func<Prospecto, OrigenDato?>> propiedad, string columna) =>
            builder
                .Property(propiedad)
                .HasColumnName(columna)
                .HasConversion(Texto<OrigenDato>())
                .HasMaxLength(20)
                .IsUnicode(false);

        void Indice(string propiedad, string columna, string indice)
        {
            builder.Property<byte[]?>(propiedad).HasColumnName(columna).HasColumnType("RAW(32)");
            builder.HasIndex(propiedad).HasDatabaseName(indice);
        }
    }

    private static ValueConverter<TEnum, string> Texto<TEnum>()
        where TEnum : struct, Enum => new(valor => ValorCls.De(valor), texto => ValorCls.A<TEnum>(texto));

    private static string Valores<TEnum>()
        where TEnum : struct, Enum => string.Join(", ", Enum.GetValues<TEnum>().Select(Literal));

    // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
    private static string Literal<TEnum>(TEnum valor)
        where TEnum : struct, Enum => $"''{ValorCls.De(valor)}''";

    private static string Juntas(string una, string otra) =>
        $"(({una} IS NULL AND {otra} IS NULL) OR ({una} IS NOT NULL AND {otra} IS NOT NULL))";
}
