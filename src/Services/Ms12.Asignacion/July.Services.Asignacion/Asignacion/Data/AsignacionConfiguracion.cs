using July.Services.Asignacion.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Asignacion.Data;

public sealed class AsignacionConfiguracion : IEntityTypeConfiguration<Models.Asignacion>
{
    public void Configure(EntityTypeBuilder<Models.Asignacion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
        var estados = string.Join(", ", Enum.GetValues<EstadoAsignacion>().Select(e => $"''{ValorCls.De(e)}''"));
        builder.ToTable("ASIGNACION", t =>
        {
            t.HasCheckConstraint("CK_ASIGNACION_ESTADO", $"ESTADO IN ({estados})");
            t.HasCheckConstraint(
                "CK_ASIGNACION_ASESOR",
                "ESTADO NOT IN (''ASIGNADO'', ''EN_GESTION'') OR (ID_ASESOR IS NOT NULL AND ID_REGLA IS NOT NULL "
                    + "AND FECHA_ASIGNACION IS NOT NULL AND VENCE_EN IS NOT NULL)"
            );
        });
        builder.HasKey(a => a.IdLead);
        builder.Property(a => a.IdLead).HasColumnName("ID_LEAD").ValueGeneratedNever();
        builder.Property(a => a.IdConversacion).HasColumnName("ID_CONVERSACION");
        builder.Property(a => a.IdProspecto).HasColumnName("ID_PROSPECTO");
        builder.Property(a => a.Linea).HasColumnName("LINEA_CODIGO").HasMaxLength(Models.Asignacion.LargoLinea);
        builder.Property(a => a.Agencia).HasColumnName("AGENCIA_CODIGO").HasMaxLength(Models.Asignacion.LargoAgencia);
        builder.Property(a => a.CitaEn).HasColumnName("CITA_EN");
        builder
            .Property(a => a.Estado)
            .HasColumnName("ESTADO")
            .HasConversion(e => ValorCls.De(e), t => ValorCls.A<EstadoAsignacion>(t))
            .HasMaxLength(12)
            .IsUnicode(false);
        builder.Property(a => a.IdAsesor).HasColumnName("ID_ASESOR");
        builder.Property(a => a.IdAsesorAnterior).HasColumnName("ID_ASESOR_ANTERIOR");
        builder.Property(a => a.IdRegla).HasColumnName("ID_REGLA");
        builder.Property(a => a.FechaAsignacion).HasColumnName("FECHA_ASIGNACION");
        builder.Property(a => a.VenceEn).HasColumnName("VENCE_EN");
        builder.Property(a => a.CreadaEn).HasColumnName("CREADA_EN");
        builder.Property(a => a.ProximoIntentoEn).HasColumnName("PROXIMO_INTENTO_EN");
        builder.Property(a => a.Intentos).HasColumnName("INTENTOS_REACTIVACION");
        builder.Property(a => a.Agotadas).HasColumnName("REACTIVACIONES_AGOTADAS");
        builder.Property(a => a.IdCita).HasColumnName("ID_CITA");
        builder.Property(a => a.FechaCita).HasColumnName("FECHA_CITA");
        builder.Property(a => a.AgenciaCita).HasColumnName("AGENCIA_CITA").HasMaxLength(Models.Asignacion.LargoAgencia);
        builder.Property(a => a.SinRespuestaEn).HasColumnName("SIN_RESPUESTA_EN");
        builder.Property(a => a.ReactivarEn).HasColumnName("REACTIVAR_EN");
        builder.Property(a => a.Version).HasColumnName("VERSION").IsConcurrencyToken();
        builder.HasIndex(a => a.ReactivarEn).HasDatabaseName("IX_ASIGNACION_REACTIVAR");
        builder.HasIndex(a => a.ProximoIntentoEn).HasDatabaseName("IX_ASIGNACION_PROXIMO");
        builder.HasIndex(a => new { a.IdAsesor, a.Estado }).HasDatabaseName("IX_ASIGNACION_ASESOR");
    }
}
