using July.Services.Auditoria.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Auditoria.Data;

/// <summary>Tabla <c>evento</c> de DAT-02 en Oracle; los checks y los triggers van en la migración.</summary>
public sealed class EventoConfiguracion : IEntityTypeConfiguration<EventoBitacora>
{
    public void Configure(EntityTypeBuilder<EventoBitacora> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("EVENTO");
        builder.HasKey(e => e.IdEvento);
        builder.Property(e => e.IdEvento).HasColumnName("ID_EVENTO").ValueGeneratedOnAdd();
        builder.Property(e => e.Secuencia).HasColumnName("SECUENCIA");
        builder.Property(e => e.OcurridoEn).HasColumnName("OCURRIDO_EN").HasColumnType("TIMESTAMP(6) WITH TIME ZONE");
        builder.Property(e => e.Entidad).HasColumnName("ENTIDAD").HasMaxLength(40);
        builder.Property(e => e.IdEntidad).HasColumnName("ID_ENTIDAD");
        builder.Property(e => e.Atributo).HasColumnName("ATRIBUTO").HasMaxLength(60);
        builder.Property(e => e.ValorAnterior).HasColumnName("VALOR_ANTERIOR").HasMaxLength(500);
        builder.Property(e => e.ValorNuevo).HasColumnName("VALOR_NUEVO").HasMaxLength(500);
        builder.Property(e => e.Metodo).HasColumnName("METODO").HasMaxLength(80).IsUnicode(false);
        builder.Property(e => e.Paso).HasColumnName("PASO").HasMaxLength(12); // «·» no es ASCII.
        builder.Property(e => e.Capacidad).HasColumnName("CAPACIDAD").HasMaxLength(10).IsUnicode(false);
        builder
            .Property(e => e.Agente)
            .HasColumnName("AGENTE_TIPO")
            .HasConversion(a => ValorCls.De(a), t => ValorCls.A<TipoAgente>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(e => e.IdColaborador).HasColumnName("ID_COLABORADOR");
        builder.Property(e => e.IdMensajeOrigen).HasColumnName("ID_MENSAJE_ORIGEN");
        builder.Property(e => e.HashAnterior).HasColumnName("HASH_ANTERIOR").HasMaxLength(32);
        builder.Property(e => e.Hash).HasColumnName("HASH").HasMaxLength(32);

        builder.HasIndex(e => e.Secuencia).IsUnique().HasDatabaseName("UQ_EVENTO_SECUENCIA");
        builder
            .HasIndex(e => new
            {
                e.IdEntidad,
                e.Entidad,
                e.Atributo,
                e.Secuencia,
            })
            .HasDatabaseName("IX_EVENTO_ENTIDAD");
        builder
            .HasIndex(e => new
            {
                e.Entidad,
                e.Atributo,
                e.OcurridoEn,
            })
            .HasDatabaseName("IX_EVENTO_EMBUDO");
    }
}

/// <summary>Tabla <c>VINCULO</c>: no está en DAT-02.</summary>
public sealed class VinculoConfiguracion : IEntityTypeConfiguration<Vinculo>
{
    public void Configure(EntityTypeBuilder<Vinculo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("VINCULO");
        builder.HasKey(v => new
        {
            v.Entidad,
            v.IdEntidad,
            v.EntidadPadre,
            v.IdPadre,
        });
        builder.Property(v => v.Entidad).HasColumnName("ENTIDAD").HasMaxLength(40);
        builder.Property(v => v.IdEntidad).HasColumnName("ID_ENTIDAD").ValueGeneratedNever();
        builder.Property(v => v.EntidadPadre).HasColumnName("ENTIDAD_PADRE").HasMaxLength(40);
        builder.Property(v => v.IdPadre).HasColumnName("ID_PADRE").ValueGeneratedNever();
        builder.HasIndex(v => new { v.IdPadre, v.EntidadPadre }).HasDatabaseName("IX_VINCULO_PADRE");
    }
}
