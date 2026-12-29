using July.BuildingBlocks.Security.Cifrado;
using July.Services.Entrega.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace July.Services.Entrega.Data;

/// <summary>Tabla <c>ficha_lead</c>. Nombres, cédula, teléfono y correo van cifrados, como en MS-04.</summary>
public sealed class FichaConfiguracion(CifradorColumna cifrador) : IEntityTypeConfiguration<FichaLead>
{
    public void Configure(EntityTypeBuilder<FichaLead> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var prioridades = string.Join(", ", Enum.GetValues<Prioridad>().Select(p => $"''{ValorCls.De(p)}''"));
        // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
        builder.ToTable("FICHA_LEAD", t =>
        {
            t.HasCheckConstraint("CK_FICHA_PRIORIDAD_VALOR", $"PRIORIDAD IN ({prioridades})");
            t.HasCheckConstraint(
                "CK_FICHA_PRIORIDAD",
                "(PRIORIDAD IS NULL AND ID_REGLA_PRIORIDAD IS NULL) OR (PRIORIDAD IS NOT NULL AND ID_REGLA_PRIORIDAD IS NOT NULL)"
            );
        });

        var cifrado = new ValueConverter<string, byte[]>(
            texto => cifrador.Cifrar(texto),
            bytes => cifrador.Descifrar(bytes)
        );

        builder.HasKey(f => f.IdLead);
        builder.Ignore(f => f.Factores);
        builder.Ignore(f => f.DatosFaltantes);
        builder.Property(f => f.IdLead).HasColumnName("ID_LEAD").ValueGeneratedNever();
        builder.Property(f => f.Revision).HasColumnName("REVISION").IsConcurrencyToken();
        builder.Property(f => f.Entregar).HasColumnName("ENTREGAR");
        builder.Property(f => f.ProximoIntento).HasColumnName("PROXIMO_INTENTO");
        builder.Property(f => f.Intentos).HasColumnName("INTENTOS");
        builder.Property(f => f.GeneradaEn).HasColumnName("GENERADA_EN");
        builder.Property(f => f.IdProspecto).HasColumnName("ID_PROSPECTO");
        builder.Property(f => f.IdConversacion).HasColumnName("ID_CONVERSACION");
        builder.Property(f => f.Linea).HasColumnName("LINEA_CODIGO").HasMaxLength(20);
        builder
            .Property(f => f.EstadoLead)
            .HasColumnName("ESTADO_LEAD")
            .HasConversion(Texto<EstadoLead>())
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(f => f.NumeroSeguimiento).HasColumnName("NUMERO_SEGUIMIENTO").HasMaxLength(20);
        builder.Property(f => f.Necesidad).HasColumnName("NECESIDAD").HasColumnType("NCLOB");
        builder
            .Property(f => f.Resultado)
            .HasColumnName("RESULTADO")
            .HasConversion(Texto<ResultadoPrecalificacion>())
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(f => f.PrecalificadoEn).HasColumnName("PRECALIFICADO_EN");
        builder.Property(f => f.IdSolicitud).HasColumnName("ID_SOLICITUD");
        builder.Property(f => f.IdSimulacion).HasColumnName("ID_SIMULACION");
        builder.Property(f => f.CapacidadPago).HasColumnName("CAPACIDAD_PAGO").HasPrecision(14, 2);
        builder.Property(f => f.ResultadoCondicionado).HasColumnName("RESULTADO_CONDICIONADO");
        builder.Property(f => f.FactoresJson).HasColumnName("FACTORES").HasColumnType("NCLOB");
        builder.Property(f => f.NumeroCasoRevision).HasColumnName("NUMERO_CASO_REVISION").HasMaxLength(40);
        builder.Property(f => f.VersionReglas).HasColumnName("VERSION_REGLAS").HasMaxLength(20);
        Cifrada(f => f.Nombres, "NOMBRES_CIFRADO");
        Cifrada(f => f.Cedula, "CEDULA_CIFRADA");
        Cifrada(f => f.Telefono, "TELEFONO_CIFRADO");
        Cifrada(f => f.Correo, "CORREO_CIFRADO");
        builder
            .Property(f => f.CondicionSocio)
            .HasColumnName("CONDICION_SOCIO")
            .HasConversion(Texto<CondicionSocio>())
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(f => f.Edad).HasColumnName("EDAD");
        builder.Property(f => f.ActividadRegistrada).HasColumnName("ACTIVIDAD_REGISTRADA").HasMaxLength(200);
        builder.Property(f => f.Monto).HasColumnName("MONTO").HasPrecision(14, 2);
        builder.Property(f => f.Plazo).HasColumnName("PLAZO");
        builder.Property(f => f.Destino).HasColumnName("DESTINO").HasMaxLength(500);
        builder.Property(f => f.IngresosMensuales).HasColumnName("INGRESOS_MENSUALES").HasPrecision(14, 2);
        builder
            .Property(f => f.IngresosOrigen)
            .HasColumnName("INGRESOS_ORIGEN")
            .HasConversion(Texto<OrigenDato>())
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(f => f.ActividadEconomica).HasColumnName("ACTIVIDAD_ECONOMICA").HasMaxLength(200);
        builder
            .Property(f => f.ActividadOrigen)
            .HasColumnName("ACTIVIDAD_ORIGEN")
            .HasConversion(Texto<OrigenDato>())
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(f => f.VersionLinea).HasColumnName("VERSION_LINEA").HasMaxLength(20);
        builder.Property(f => f.Tasa).HasColumnName("TASA").HasPrecision(7, 4);
        builder.Property(f => f.CuotaMensual).HasColumnName("CUOTA_MENSUAL").HasPrecision(14, 2);
        builder.Property(f => f.TotalPagar).HasColumnName("TOTAL_PAGAR").HasPrecision(14, 2);
        builder.Property(f => f.IdCita).HasColumnName("ID_CITA");
        builder.Property(f => f.Agencia).HasColumnName("AGENCIA_CODIGO").HasMaxLength(10);
        builder.Property(f => f.FechaCita).HasColumnName("FECHA_CITA");
        builder.Property(f => f.CitaRegistradaEn).HasColumnName("CITA_REGISTRADA_EN");
        builder.Property(f => f.ReactivacionesAgotadasEn).HasColumnName("REACTIVACIONES_AGOTADAS_EN");
        builder.Property(f => f.CitaConfirmadaEn).HasColumnName("CITA_CONFIRMADA_EN");
        builder
            .Property(f => f.Prioridad)
            .HasColumnName("PRIORIDAD")
            .HasConversion(Texto<Prioridad>())
            .HasMaxLength(10)
            .IsUnicode(false);
        builder.Property(f => f.IdReglaPrioridad).HasColumnName("ID_REGLA_PRIORIDAD");
        builder.Property(f => f.CerradoEn).HasColumnName("CERRADO_EN");
        Cifrada(f => f.MotivoCierre, "MOTIVO_CIERRE_CIFRADO");
        builder.Property(f => f.IdAsesor).HasColumnName("ID_ASESOR");
        builder.Property(f => f.FechaAsignacion).HasColumnName("FECHA_ASIGNACION");

        builder.HasIndex(f => f.IdProspecto).HasDatabaseName("IX_FICHA_PROSPECTO");
        builder.HasIndex(f => f.ProximoIntento).HasDatabaseName("IX_FICHA_PENDIENTE");

        void Cifrada(System.Linq.Expressions.Expression<Func<FichaLead, string?>> propiedad, string columna) =>
            builder
                .Property(propiedad)
                .HasColumnName(columna)
                .HasColumnType("BLOB")
                .HasConversion((ValueConverter)cifrado);
    }

    private static ValueConverter<T, string> Texto<T>()
        where T : struct, Enum => new(v => ValorCls.De(v), t => ValorCls.A<T>(t));
}
