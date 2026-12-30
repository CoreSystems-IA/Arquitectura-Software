using July.Services.Leads.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Leads.Data;

/// <summary>Tabla <c>lead</c> de DAT-02 en Oracle, sin claves foráneas a otros esquemas.</summary>
public sealed class LeadConfiguracion : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
        var estados = string.Join(", ", Enum.GetValues<EstadoLead>().Select(e => $"''{ValorCls.De(e)}''"));
        var prioridades = string.Join(", ", Enum.GetValues<Prioridad>().Select(p => $"''{ValorCls.De(p)}''"));
        builder.ToTable("LEAD", t =>
        {
            t.HasCheckConstraint("CK_LEAD_ESTADO", $"ESTADO IN ({estados})");
            t.HasCheckConstraint("CK_LEAD_PRIORIDAD_VALOR", $"PRIORIDAD IN ({prioridades})");
            t.HasCheckConstraint(
                "CK_LEAD_PRIORIDAD",
                "(PRIORIDAD IS NULL AND ID_REGLA_PRIORIDAD IS NULL) OR (PRIORIDAD IS NOT NULL AND ID_REGLA_PRIORIDAD IS NOT NULL)"
            );
            t.HasCheckConstraint(
                "CK_LEAD_ASIGNACION",
                "(ID_ASESOR IS NULL AND FECHA_ASIGNACION IS NULL AND ID_REGLA_ENRUTAMIENTO IS NULL) OR (ID_ASESOR IS NOT NULL AND FECHA_ASIGNACION IS NOT NULL AND ID_REGLA_ENRUTAMIENTO IS NOT NULL)"
            );
            t.HasCheckConstraint(
                "CK_LEAD_ESTADO_ASESOR",
                "ESTADO NOT IN (''ASIGNADO'', ''EN_GESTION'') OR ID_ASESOR IS NOT NULL"
            );
            t.HasCheckConstraint("CK_LEAD_INTENTOS", "INTENTOS_REACTIVACION >= 0");
            // Se añade con ALTER TABLE, que no va en EXECUTE IMMEDIATE: comillas sencillas.
            t.HasCheckConstraint("CK_LEAD_MOTIVO", "ESTADO <> 'PERDIDO' OR MOTIVO_CIERRE IS NOT NULL");
            t.HasCheckConstraint("CK_LEAD_CRM", "CRM_SINCRONIZADO_EN IS NULL OR ID_CRM IS NOT NULL");
        });

        builder.HasKey(l => l.IdLead);
        builder.Ignore(l => l.AdmiteLinea);
        builder.Ignore(l => l.Cerrado);
        builder.Property(l => l.MotivoCierre).HasColumnName("MOTIVO_CIERRE").HasMaxLength(Lead.LargoMotivo);
        builder.Property(l => l.SolicitudAprobada).HasColumnName("SOLICITUD_APROBADA");
        builder.Property(l => l.IdLead).HasColumnName("ID_LEAD").ValueGeneratedNever();
        builder
            .Property(l => l.NumeroSeguimiento)
            .HasColumnName("NUMERO_SEGUIMIENTO")
            .HasMaxLength(Lead.LargoNumero)
            .IsUnicode(false);
        builder.Property(l => l.IdProspecto).HasColumnName("ID_PROSPECTO");
        builder.Property(l => l.IdConversacion).HasColumnName("ID_CONVERSACION");
        builder.Property(l => l.LineaCodigo).HasColumnName("LINEA_CODIGO").HasMaxLength(Lead.LargoLinea);
        builder.Property(l => l.Necesidad).HasColumnName("NECESIDAD").HasColumnType("NCLOB");
        builder
            .Property(l => l.Estado)
            .HasColumnName("ESTADO")
            .HasConversion(estado => ValorCls.De(estado), texto => ValorCls.A<EstadoLead>(texto))
            .HasMaxLength(20)
            .IsUnicode(false)
            // Dos escrituras a la vez: la segunda relee y no devuelve atrás el estado.
            .IsConcurrencyToken();
        builder.Property(l => l.FechaRegistro).HasColumnName("FECHA_REGISTRO");

        builder
            .Property(l => l.Prioridad)
            .HasColumnName("PRIORIDAD")
            .HasConversion(p => ValorCls.De(p!.Value), t => ValorCls.A<Prioridad>(t))
            .HasMaxLength(10)
            .IsUnicode(false);
        builder.Property(l => l.IdReglaPrioridad).HasColumnName("ID_REGLA_PRIORIDAD");
        // Con dos réplicas, la que escribe lo más viejo relee en vez de pisar.
        builder.Property(l => l.PrioridadEn).HasColumnName("PRIORIDAD_EN").IsConcurrencyToken();
        builder.Property(l => l.IdAsesor).HasColumnName("ID_ASESOR");
        builder.Property(l => l.FechaAsignacion).HasColumnName("FECHA_ASIGNACION").IsConcurrencyToken();
        builder.Property(l => l.IdReglaEnrutamiento).HasColumnName("ID_REGLA_ENRUTAMIENTO");
        builder.Property(l => l.IntentosReactivacion).HasColumnName("INTENTOS_REACTIVACION").HasPrecision(5);
        builder.Property(l => l.IdCrm).HasColumnName("ID_CRM").HasMaxLength(64).IsUnicode(false);
        builder.Property(l => l.CrmSincronizadoEn).HasColumnName("CRM_SINCRONIZADO_EN").IsConcurrencyToken();
        builder.HasIndex(l => l.IdCrm).IsUnique().HasDatabaseName("UQ_LEAD_ID_CRM").HasFilter(null);
        builder.HasIndex(l => l.IdAsesor).HasDatabaseName("IX_LEAD_ASESOR");

        builder.HasIndex(l => l.NumeroSeguimiento).IsUnique().HasDatabaseName("UQ_LEAD_NUMERO");
        builder.HasIndex(l => l.IdConversacion).IsUnique().HasDatabaseName("UQ_LEAD_CONVERSACION");
        builder.HasIndex(l => l.IdProspecto).HasDatabaseName("IX_LEAD_PROSPECTO");
        builder.HasIndex(l => l.Estado).HasDatabaseName("IX_LEAD_ESTADO");
    }
}
