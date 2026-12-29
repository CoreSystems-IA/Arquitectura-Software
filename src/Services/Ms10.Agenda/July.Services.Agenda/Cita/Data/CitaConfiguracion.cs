using July.Services.Agenda.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Agenda.Data;

/// <summary>
/// Tabla <c>cita</c> de DAT-02 en Oracle, sin claves foráneas a otros esquemas. Un horario publicado, una cita: lo
/// garantizan la clave foránea a <c>HORARIO_AGENCIA</c> y el índice único.
/// </summary>
public sealed class CitaConfiguracion : IEntityTypeConfiguration<Models.Cita>
{
    public void Configure(EntityTypeBuilder<Models.Cita> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
        var estados = string.Join(", ", Enum.GetValues<EstadoCita>().Select(e => $"''{ValorCls.De(e)}''"));
        builder.ToTable("CITA", t =>
        {
            t.HasCheckConstraint("CK_CITA_ESTADO", $"ESTADO IN ({estados})");
            t.HasCheckConstraint(
                "CK_CITA_RECORDATORIO",
                "FECHA_RECORDATORIO IS NULL OR FECHA_RECORDATORIO < FECHA_HORA"
            );
        });

        builder.HasKey(c => c.IdCita);
        builder.Property(c => c.IdCita).HasColumnName("ID_CITA").ValueGeneratedNever();
        builder.Property(c => c.IdLead).HasColumnName("ID_LEAD");
        builder
            .Property(c => c.Agencia)
            .HasColumnName("AGENCIA_CODIGO")
            .HasMaxLength(Models.Agencia.LargoCodigo)
            .IsUnicode(false);
        builder.Property(c => c.FechaHora).HasColumnName("FECHA_HORA").HasConversion<FechaUtc>();
        builder
            .Property(c => c.Estado)
            .HasColumnName("ESTADO")
            .HasConversion(e => ValorCls.De(e), t => ValorCls.A<EstadoCita>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(c => c.ReservadaEn).HasColumnName("RESERVADA_EN");
        builder.Property(c => c.FechaRecordatorio).HasColumnName("FECHA_RECORDATORIO").HasConversion<FechaUtc>();
        builder.Property(c => c.RecordatorioEnviadoEn).HasColumnName("RECORDATORIO_ENVIADO_EN");
        builder.Property(c => c.ProximoAvisoEn).HasColumnName("PROXIMO_AVISO_EN").HasConversion<FechaUtc>();
        builder.Property(c => c.Version).HasColumnName("VERSION").IsConcurrencyToken();
        builder.HasIndex(c => c.ProximoAvisoEn).HasDatabaseName("IX_CITA_PROXIMO_AVISO");

        builder
            .HasOne<HorarioAgencia>()
            .WithMany()
            .HasForeignKey(c => new { c.Agencia, c.FechaHora })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.Agencia, c.FechaHora }).IsUnique().HasDatabaseName("UQ_CITA_HORARIO");
        builder.HasIndex(c => c.IdLead).HasDatabaseName("IX_CITA_LEAD");
    }
}

public sealed class AsesorLeadConfiguracion : IEntityTypeConfiguration<AsesorLead>
{
    public void Configure(EntityTypeBuilder<AsesorLead> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("ASESOR_LEAD");
        builder.HasKey(a => a.IdLead);
        builder.Property(a => a.IdLead).HasColumnName("ID_LEAD").ValueGeneratedNever();
        builder.Property(a => a.IdAsesor).HasColumnName("ID_ASESOR");
        builder.Property(a => a.AsignadoEn).HasColumnName("ASIGNADO_EN");
        builder.Property(a => a.CerradoEn).HasColumnName("CERRADO_EN");
        builder.Property(a => a.Version).HasColumnName("VERSION").IsConcurrencyToken();
    }
}
