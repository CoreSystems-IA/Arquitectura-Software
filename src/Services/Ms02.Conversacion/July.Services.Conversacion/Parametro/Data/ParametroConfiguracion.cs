using July.Services.Conversaciones.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Conversaciones.Data;

/// <summary>Tabla <c>parametro</c> de DAT-02, sin la clave foránea a <c>colaborador</c>.</summary>
public sealed class ParametroConfiguracion : IEntityTypeConfiguration<Parametro>
{
    public void Configure(EntityTypeBuilder<Parametro> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PARAMETRO", t =>
        {
            t.HasCheckConstraint("CK_PARAMETRO_APROBADO", "VIGENTE = 0 OR APROBADO_POR IS NOT NULL");
            t.HasCheckConstraint("CK_PARAMETRO_DOS_PERSONAS", "APROBADO_POR <> PUBLICADO_POR");
        });
        builder.HasKey(p => p.IdParametro);
        builder.Property(p => p.IdParametro).HasColumnName("ID_PARAMETRO").ValueGeneratedNever();
        builder.Property(p => p.Clave).HasColumnName("CLAVE").HasMaxLength(Parametro.LargoClave);
        builder.Property(p => p.Valor).HasColumnName("VALOR").HasMaxLength(Parametro.LargoValor);
        builder.Property(p => p.Version).HasColumnName("VERSION").HasMaxLength(Parametro.LargoVersion);
        builder.Property(p => p.Vigente).HasColumnName("VIGENTE");
        builder.Property(p => p.PublicadoPor).HasColumnName("PUBLICADO_POR");
        builder.Property(p => p.PublicadoEn).HasColumnName("PUBLICADO_EN");
        // De concurrencia: aprobar y descartar solo afectan a una fila que sigue pendiente.
        builder.Property(p => p.AprobadoPor).HasColumnName("APROBADO_POR").IsConcurrencyToken();
        builder.HasIndex(p => new { p.Clave, p.Version }).IsUnique().HasDatabaseName("UQ_PARAMETRO_VERSION");
    }
}
