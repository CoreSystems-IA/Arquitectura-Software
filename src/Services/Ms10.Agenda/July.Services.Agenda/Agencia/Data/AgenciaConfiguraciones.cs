using July.Services.Agenda.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace July.Services.Agenda.Data;

public sealed class AgenciaConfiguracion : IEntityTypeConfiguration<Models.Agencia>
{
    public void Configure(EntityTypeBuilder<Models.Agencia> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("AGENCIA");
        builder.HasKey(a => a.Codigo);
        builder
            .Property(a => a.Codigo)
            .HasColumnName("CODIGO")
            .HasMaxLength(Models.Agencia.LargoCodigo)
            .IsUnicode(false);
        builder.Property(a => a.Nombre).HasColumnName("NOMBRE").HasMaxLength(Models.Agencia.LargoNombre);
        builder.Property(a => a.Activa).HasColumnName("ACTIVA");
    }
}

public sealed class HorarioAgenciaConfiguracion : IEntityTypeConfiguration<HorarioAgencia>
{
    public void Configure(EntityTypeBuilder<HorarioAgencia> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("HORARIO_AGENCIA");
        builder.HasKey(h => new { h.Agencia, h.FechaHora });
        builder
            .Property(h => h.Agencia)
            .HasColumnName("AGENCIA")
            .HasMaxLength(Models.Agencia.LargoCodigo)
            .IsUnicode(false);
        builder.Property(h => h.FechaHora).HasColumnName("FECHA_HORA").HasConversion<FechaUtc>();
        builder.Property(h => h.PublicadoPor).HasColumnName("PUBLICADO_POR");
        builder.Property(h => h.PublicadoEn).HasColumnName("PUBLICADO_EN");
        builder.HasOne<Models.Agencia>().WithMany().HasForeignKey(h => h.Agencia).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>
/// Los horarios se guardan en UTC sin zona: Oracle no admite <c>TIMESTAMP WITH TIME ZONE</c> en una clave.
/// </summary>
internal sealed class FechaUtc()
    : ValueConverter<DateTimeOffset, DateTime>(f => f.UtcDateTime, f => new DateTimeOffset(f, TimeSpan.Zero));
